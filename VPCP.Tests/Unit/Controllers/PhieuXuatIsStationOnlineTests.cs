using VPCP.Core.Entities.Legacy;
using VPCP.Core.Interfaces;
using VPCP.Infrastructure.Data;
using VPCP.Tests.Helpers;
using VPCP.Web.Controllers;
using VPCP.Web.Models;
using VPCP.Web.Services;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Moq;

namespace VPCP.Tests.Unit.Controllers;

/// <summary>
/// Tests for VIS-06: PhieuXuatController.Index projects IsStationOnline
/// using the 2-minute STATUS_UPDATED_AT threshold from McTramtrons.
/// </summary>
public class PhieuXuatIsStationOnlineTests
{
    // ── Shared helpers ──

    private static Mock<ITenantContext> CreateTenantMock(
        int tenantId = 1, bool isSuperAdmin = true, int? stationId = null)
    {
        var tenant = new Mock<ITenantContext>();
        tenant.Setup(t => t.TenantId).Returns(tenantId);
        tenant.Setup(t => t.IsSuperAdmin).Returns(isSuperAdmin);
        tenant.Setup(t => t.IsTenantAdmin).Returns(false);
        tenant.Setup(t => t.StationId).Returns(stationId);
        tenant.Setup(t => t.StationName).Returns((string?)null);
        return tenant;
    }

    private static PhieuXuatController CreateController(AppDbContext db, ITenantContext tenantContext)
    {
        var docxService = new Mock<IDocxExportService>();
        var env = new Mock<IWebHostEnvironment>();
        env.Setup(e => e.WebRootPath).Returns(Path.GetTempPath());
        var auditService = Mock.Of<IAuditService>();
        var ctrl = new PhieuXuatController(db, tenantContext, docxService.Object, env.Object, auditService);
        ctrl.TempData = new TempDataDictionary(new DefaultHttpContext(), Mock.Of<ITempDataProvider>());
        return ctrl;
    }

    /// <summary>
    /// Seed a minimal McLstron ticket with the given MATRAM, dated today.
    /// </summary>
    private static async Task SeedTicketWithMatram(AppDbContext db, int sttlstron, int matram)
    {
        db.McLstrons.Add(new McLstron
        {
            STTLSTRON = sttlstron,
            MATRAM = matram,
            MALSTRON = sttlstron * 10,
            NGAYTRON = DateTime.Today,
            BIENSO = "51A-99999",
            TENMACBETONG = "M300",
            SOPHIEU = sttlstron,
            TENLAIXE = "Test Driver"
        });
        await db.SaveChangesAsync();
    }

    // ══════════════════════════════════════════════════════════════════════
    //  IsStationOnline — VIS-06 projection tests
    // ══════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task IsStationOnline_True_WhenStatusUpdatedAtWithin2Minutes()
    {
        using var db = new TestDbFactory();

        // McTramtron with STATUS_UPDATED_AT 90 seconds ago — within 2-minute window
        db.Context.McTramtrons.Add(new McTramtron
        {
            MATRAM = 10,
            TENTRAM = "Trạm Test",
            STATUS_UPDATED_AT = DateTime.Now.AddSeconds(-90)
        });
        await db.Context.SaveChangesAsync();

        await SeedTicketWithMatram(db.Context, sttlstron: 1, matram: 10);

        var tenant = CreateTenantMock(isSuperAdmin: true);
        var ctrl = CreateController(db.Context, tenant.Object);

        var result = await ctrl.Index(date: DateTime.Today);

        var view = result.Should().BeOfType<ViewResult>().Subject;
        var model = view.Model.Should().BeOfType<PhieuXuatIndexViewModel>().Subject;
        model.Items.Should().ContainSingle();
        model.Items[0].IsStationOnline.Should().BeTrue();
    }

    [Fact]
    public async Task IsStationOnline_False_WhenStatusUpdatedAtOlderThan2Minutes()
    {
        using var db = new TestDbFactory();

        // McTramtron with STATUS_UPDATED_AT 5 minutes ago — outside 2-minute window
        db.Context.McTramtrons.Add(new McTramtron
        {
            MATRAM = 10,
            TENTRAM = "Trạm Test",
            STATUS_UPDATED_AT = DateTime.Now.AddMinutes(-5)
        });
        await db.Context.SaveChangesAsync();

        await SeedTicketWithMatram(db.Context, sttlstron: 1, matram: 10);

        var tenant = CreateTenantMock(isSuperAdmin: true);
        var ctrl = CreateController(db.Context, tenant.Object);

        var result = await ctrl.Index(date: DateTime.Today);

        var view = result.Should().BeOfType<ViewResult>().Subject;
        var model = view.Model.Should().BeOfType<PhieuXuatIndexViewModel>().Subject;
        model.Items.Should().ContainSingle();
        model.Items[0].IsStationOnline.Should().BeFalse();
    }

    [Fact]
    public async Task IsStationOnline_False_WhenStatusUpdatedAtIsNull()
    {
        using var db = new TestDbFactory();

        // McTramtron exists but STATUS_UPDATED_AT is null — no recent sync
        db.Context.McTramtrons.Add(new McTramtron
        {
            MATRAM = 10,
            TENTRAM = "Trạm Test",
            STATUS_UPDATED_AT = null
        });
        await db.Context.SaveChangesAsync();

        await SeedTicketWithMatram(db.Context, sttlstron: 1, matram: 10);

        var tenant = CreateTenantMock(isSuperAdmin: true);
        var ctrl = CreateController(db.Context, tenant.Object);

        var result = await ctrl.Index(date: DateTime.Today);

        var view = result.Should().BeOfType<ViewResult>().Subject;
        var model = view.Model.Should().BeOfType<PhieuXuatIndexViewModel>().Subject;
        model.Items.Should().ContainSingle();
        model.Items[0].IsStationOnline.Should().BeFalse();
    }

    [Fact]
    public async Task IsStationOnline_False_WhenMATRAMNotInMcTramtrons()
    {
        using var db = new TestDbFactory();

        // No McTramtron row seeded — MATRAM 99 has no corresponding station record
        await SeedTicketWithMatram(db.Context, sttlstron: 1, matram: 99);

        var tenant = CreateTenantMock(isSuperAdmin: true);
        var ctrl = CreateController(db.Context, tenant.Object);

        var result = await ctrl.Index(date: DateTime.Today);

        var view = result.Should().BeOfType<ViewResult>().Subject;
        var model = view.Model.Should().BeOfType<PhieuXuatIndexViewModel>().Subject;
        model.Items.Should().ContainSingle();
        model.Items[0].IsStationOnline.Should().BeFalse();
    }
}
