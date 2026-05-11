using VPCP.Core.Entities.Legacy;
using VPCP.Core.Interfaces;
using VPCP.Infrastructure.Data;
using VPCP.Tests.Helpers;
using VPCP.Web.Controllers;
using VPCP.Web.Models;
using VPCP.Web.Resources;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Moq;

namespace VPCP.Tests.Unit.Controllers;

/// <summary>
/// Tests for KieuDongBoController:
/// - KEYSEVER read/write across all tenant stations
/// - KIEUDONGBO/KIEUDONGBOMAC shared across tenant
/// - ISSYNC null enforcement on save
/// - Trim whitespace on KEYSEVER
/// </summary>
public class KieuDongBoControllerTests
{
    private static (Mock<IAuditService> audit, Mock<ITenantContext> tenant) CreateMocks(int tenantId = 1)
    {
        var audit = new Mock<IAuditService>();
        audit.Setup(a => a.LogAsync(
                It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(),
                It.IsAny<object>(), It.IsAny<object>()))
            .Returns(Task.CompletedTask);

        var tenant = new Mock<ITenantContext>();
        tenant.Setup(t => t.IsSuperAdmin).Returns(false);
        tenant.Setup(t => t.TenantId).Returns(tenantId);
        return (audit, tenant);
    }

    private static TempDataDictionary MakeTempData()
        => new(new DefaultHttpContext(), Mock.Of<ITempDataProvider>());

    private static void SeedStations(AppDbContext db, int tenantId, int count)
    {
        for (int i = 1; i <= count; i++)
        {
            db.McTramtrons.Add(new McTramtron
            {
                MATRAM = tenantId * 100 + i,
                MACHUTRAM = tenantId,
                TENTRAM = $"Trạm {i}",
                KIEUDONGBO = 0,
                KIEUDONGBOMAC = 0,
                KEYSEVER = "old-key",
                ISSYNC = true // non-null to verify it gets cleared
            });
        }
        db.SaveChanges();
    }

    // ── Index GET ──

    [Fact]
    public async Task Index_Get_ReadsKeySeverFromFirstStation()
    {
        using var db = new TestDbFactory();
        SeedStations(db.Context, tenantId: 1, count: 3);
        var (audit, tenant) = CreateMocks(tenantId: 1);
        var ctrl = new KieuDongBoController(db.Context, audit.Object, tenant.Object, LocalizerHelper.CreateMock<SharedResources>());

        var result = await ctrl.Index();

        var view = result.Should().BeOfType<ViewResult>().Subject;
        var model = view.Model.Should().BeOfType<KieuDongBoViewModel>().Subject;
        model.KEYSEVER.Should().Be("old-key");
        model.KIEUDONGBO.Should().Be(0);
        model.KIEUDONGBOMAC.Should().Be(0);
    }

    [Fact]
    public async Task Index_Get_NoStations_DefaultValues()
    {
        using var db = new TestDbFactory();
        // No stations for tenant 99
        var (audit, tenant) = CreateMocks(tenantId: 99);
        var ctrl = new KieuDongBoController(db.Context, audit.Object, tenant.Object, LocalizerHelper.CreateMock<SharedResources>());

        var result = await ctrl.Index();

        var view = result.Should().BeOfType<ViewResult>().Subject;
        var model = view.Model.Should().BeOfType<KieuDongBoViewModel>().Subject;
        model.KEYSEVER.Should().BeNull();
        model.KIEUDONGBO.Should().Be(0);
    }

    // ── Index POST ──

    [Fact]
    public async Task Post_UpdatesAllStationsInTenant()
    {
        using var db = new TestDbFactory();
        SeedStations(db.Context, tenantId: 1, count: 3);
        // Also add a station in another tenant — should NOT be affected
        SeedStations(db.Context, tenantId: 2, count: 1);

        var (audit, tenant) = CreateMocks(tenantId: 1);
        var ctrl = new KieuDongBoController(db.Context, audit.Object, tenant.Object, LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };

        var model = new KieuDongBoViewModel
        {
            KIEUDONGBO = 2,
            KIEUDONGBOMAC = 1,
            KEYSEVER = "new-key-123"
        };

        var result = await ctrl.Index(model);

        result.Should().BeOfType<RedirectToActionResult>();

        // All 3 stations of tenant 1 updated
        var tenant1Stations = db.Context.McTramtrons.Where(t => t.MACHUTRAM == 1).ToList();
        tenant1Stations.Should().HaveCount(3);
        foreach (var s in tenant1Stations)
        {
            s.KIEUDONGBO.Should().Be(2);
            s.KIEUDONGBOMAC.Should().Be(1);
            s.KEYSEVER.Should().Be("new-key-123");
            s.ISSYNC.Should().BeNull(); // K008: cleared for re-sync
        }

        // Tenant 2 station NOT affected
        var tenant2Station = db.Context.McTramtrons.Single(t => t.MACHUTRAM == 2);
        tenant2Station.KEYSEVER.Should().Be("old-key");
        tenant2Station.KIEUDONGBO.Should().Be(0);
    }

    [Fact]
    public async Task Post_TrimsKeySever()
    {
        using var db = new TestDbFactory();
        SeedStations(db.Context, tenantId: 1, count: 1);
        var (audit, tenant) = CreateMocks(tenantId: 1);
        var ctrl = new KieuDongBoController(db.Context, audit.Object, tenant.Object, LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };

        var model = new KieuDongBoViewModel { KEYSEVER = "  abc-key-123  " };

        await ctrl.Index(model);

        db.Context.McTramtrons.First().KEYSEVER.Should().Be("abc-key-123");
    }

    [Fact]
    public async Task Post_NullKeySever_SetsNull()
    {
        using var db = new TestDbFactory();
        SeedStations(db.Context, tenantId: 1, count: 1);
        var (audit, tenant) = CreateMocks(tenantId: 1);
        var ctrl = new KieuDongBoController(db.Context, audit.Object, tenant.Object, LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };

        var model = new KieuDongBoViewModel { KEYSEVER = null };

        await ctrl.Index(model);

        db.Context.McTramtrons.First().KEYSEVER.Should().BeNull();
    }

    [Fact]
    public async Task Post_TenantIsolation_DoesNotAffectOtherTenant()
    {
        using var db = new TestDbFactory();
        SeedStations(db.Context, tenantId: 1, count: 2);
        SeedStations(db.Context, tenantId: 2, count: 2);

        var (audit, tenant) = CreateMocks(tenantId: 1);
        var ctrl = new KieuDongBoController(db.Context, audit.Object, tenant.Object, LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };

        await ctrl.Index(new KieuDongBoViewModel { KIEUDONGBO = 2, KIEUDONGBOMAC = 2, KEYSEVER = "tenant1-key" });

        // Tenant 2 unaffected
        var t2 = db.Context.McTramtrons.Where(t => t.MACHUTRAM == 2).ToList();
        foreach (var s in t2)
        {
            s.KEYSEVER.Should().Be("old-key");
            s.KIEUDONGBO.Should().Be(0);
            s.ISSYNC.Should().Be(true); // not cleared
        }
    }
}
