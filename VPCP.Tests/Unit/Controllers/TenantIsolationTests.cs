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
using Microsoft.Extensions.Caching.Memory;
using Moq;

namespace VPCP.Tests.Unit.Controllers;

/// <summary>
/// Cross-cutting tenant data isolation tests.
/// Verifies that each controller's FindWithScope / tenant scoping
/// prevents cross-tenant data access for all entity types.
///
/// Security contract: a user in Tenant A must NEVER see, edit, or delete
/// data belonging to Tenant B's stations.
/// </summary>
public class TenantIsolationTests
{
    private static (Mock<IAuditService> audit, Mock<ITenantContext> tenant) Mocks(
        int tenantId, bool isSuperAdmin = false, int? stationId = null)
    {
        var audit = new Mock<IAuditService>();
        audit.Setup(a => a.LogAsync(
                It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(),
                It.IsAny<object>(), It.IsAny<object>()))
            .Returns(Task.CompletedTask);

        var tenant = new Mock<ITenantContext>() { CallBase = true };
        tenant.Setup(t => t.IsSuperAdmin).Returns(isSuperAdmin);
        tenant.Setup(t => t.IsTenantAdmin).Returns(!isSuperAdmin);
        tenant.Setup(t => t.TenantId).Returns(tenantId);
        tenant.Setup(t => t.StationId).Returns(stationId);
        return (audit, tenant);
    }

    private static TempDataDictionary MakeTempData()
        => new(new DefaultHttpContext(), Mock.Of<ITempDataProvider>());

    private static IMemoryCache MakeCache() =>
        new MemoryCache(new MemoryCacheOptions());

    private static void SeedTwoTenants(AppDbContext db)
    {
        // Tenant 1: stations 1, 2
        db.McTramtrons.AddRange(
            new McTramtron { MATRAM = 1, MACHUTRAM = 1, TENTRAM = "T1-S1" },
            new McTramtron { MATRAM = 2, MACHUTRAM = 1, TENTRAM = "T1-S2" }
        );
        // Tenant 2: station 3
        db.McTramtrons.Add(new McTramtron { MATRAM = 3, MACHUTRAM = 2, TENTRAM = "T2-S3" });

        // KhachHang
        db.McKhachhangs.AddRange(
            new McKhachhang { MAKH = 1, TENKHACHHANG = "KH Tenant1", MATRAM = 1, MACHUTRAM = 1 },
            new McKhachhang { MAKH = 2, TENKHACHHANG = "KH Tenant2", MATRAM = 3, MACHUTRAM = 2 }
        );

        // Xe
        db.McXes.AddRange(
            new McXe { MAXE = 1, BIENSO = "T1-Xe", MATRAM = 1, MACHUTRAM = 1 },
            new McXe { MAXE = 2, BIENSO = "T2-Xe", MATRAM = 3, MACHUTRAM = 2 }
        );

        // DuAn (no MACHUTRAM — scoped via MATRAM)
        db.McDuans.AddRange(
            new McDuan { MADUAN = 1, TENDUAN = "DA Tenant1", MATRAM = 1 },
            new McDuan { MADUAN = 2, TENDUAN = "DA Tenant2", MATRAM = 3 }
        );

        // PhuGia (no MACHUTRAM — scoped via MATRAM)
        db.McPhugias.AddRange(
            new McPhugia { MAPG = 1, TENPG = "PG Tenant1", MATRAM = 1 },
            new McPhugia { MAPG = 2, TENPG = "PG Tenant2", MATRAM = 3 }
        );

        db.SaveChanges();
    }

    // ══════════════════════════════════════════════════════════════════════
    //  KhachHang — Tenant 1 cannot access Tenant 2's customer
    // ══════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task KhachHang_Index_TenantScoped()
    {
        using var db = new TestDbFactory();
        SeedTwoTenants(db.Context);
        var (audit, tenant) = Mocks(tenantId: 1);
        var ctrl = new KhachHangController(db.Context, audit.Object, tenant.Object, LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };

        var result = await ctrl.Index();

        var view = result.Should().BeOfType<ViewResult>().Subject;
        var items = view.Model.Should().BeAssignableTo<List<KhachHangViewModel>>().Subject;
        items.Should().HaveCount(1);
        items[0].TENKHACHHANG.Should().Be("KH Tenant1");
    }

    [Fact]
    public async Task KhachHang_Edit_CrossTenant_NotFound()
    {
        using var db = new TestDbFactory();
        SeedTwoTenants(db.Context);
        var (audit, tenant) = Mocks(tenantId: 1);
        var ctrl = new KhachHangController(db.Context, audit.Object, tenant.Object, LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };

        var result = await ctrl.Edit(2); // KH Tenant2

        result.Should().BeOfType<NotFoundResult>();
    }

    [Fact]
    public async Task KhachHang_Delete_CrossTenant_NotFound()
    {
        using var db = new TestDbFactory();
        SeedTwoTenants(db.Context);
        var (audit, tenant) = Mocks(tenantId: 1);
        var ctrl = new KhachHangController(db.Context, audit.Object, tenant.Object, LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };

        var result = await ctrl.Delete(2);

        result.Should().BeOfType<NotFoundResult>();
        db.Context.McKhachhangs.Should().HaveCount(2); // nothing deleted
    }

    // ══════════════════════════════════════════════════════════════════════
    //  Xe — same pattern
    // ══════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task Xe_Index_TenantScoped()
    {
        using var db = new TestDbFactory();
        SeedTwoTenants(db.Context);
        var (audit, tenant) = Mocks(tenantId: 1);
        var ctrl = new XeController(db.Context, audit.Object, tenant.Object, LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };

        var result = await ctrl.Index();

        var view = result.Should().BeOfType<ViewResult>().Subject;
        var items = view.Model.Should().BeAssignableTo<List<XeViewModel>>().Subject;
        items.Should().HaveCount(1);
        items[0].BIENSO.Should().Be("T1-Xe");
    }

    [Fact]
    public async Task Xe_Edit_CrossTenant_NotFound()
    {
        using var db = new TestDbFactory();
        SeedTwoTenants(db.Context);
        var (audit, tenant) = Mocks(tenantId: 1);
        var ctrl = new XeController(db.Context, audit.Object, tenant.Object, LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };

        var result = await ctrl.Edit(2);

        result.Should().BeOfType<NotFoundResult>();
    }

    // ══════════════════════════════════════════════════════════════════════
    //  DuAn — scoped via station membership (no MACHUTRAM)
    // ══════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task DuAn_Index_TenantScoped()
    {
        using var db = new TestDbFactory();
        SeedTwoTenants(db.Context);
        var (audit, tenant) = Mocks(tenantId: 1);
        var ctrl = new DuAnController(db.Context, audit.Object, tenant.Object, LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };

        var result = await ctrl.Index();

        var view = result.Should().BeOfType<ViewResult>().Subject;
        var items = view.Model.Should().BeAssignableTo<List<DuAnViewModel>>().Subject;
        items.Should().HaveCount(1);
        items[0].TENDUAN.Should().Be("DA Tenant1");
    }

    [Fact]
    public async Task DuAn_Edit_CrossTenant_NotFound()
    {
        using var db = new TestDbFactory();
        SeedTwoTenants(db.Context);
        var (audit, tenant) = Mocks(tenantId: 1);
        var ctrl = new DuAnController(db.Context, audit.Object, tenant.Object, LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };

        var result = await ctrl.Edit(2); // DA Tenant2

        result.Should().BeOfType<NotFoundResult>();
    }

    // ══════════════════════════════════════════════════════════════════════
    //  PhuGia — scoped via station membership
    // ══════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task PhuGia_Index_TenantScoped()
    {
        using var db = new TestDbFactory();
        SeedTwoTenants(db.Context);
        var (audit, tenant) = Mocks(tenantId: 1);
        var ctrl = new PhuGiaController(db.Context, audit.Object, tenant.Object, LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };

        var result = await ctrl.Index();

        var view = result.Should().BeOfType<ViewResult>().Subject;
        var items = view.Model.Should().BeAssignableTo<List<PhuGiaViewModel>>().Subject;
        items.Should().HaveCount(1);
        items[0].TENPG.Should().Be("PG Tenant1");
    }

    [Fact]
    public async Task PhuGia_Edit_CrossTenant_NotFound()
    {
        using var db = new TestDbFactory();
        SeedTwoTenants(db.Context);
        var (audit, tenant) = Mocks(tenantId: 1);
        var ctrl = new PhuGiaController(db.Context, audit.Object, tenant.Object, LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };

        var result = await ctrl.Edit(2);

        result.Should().BeOfType<NotFoundResult>();
    }

    // ══════════════════════════════════════════════════════════════════════
    //  TramTron — scoped via MACHUTRAM
    // ══════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task TramTron_Index_TenantScoped()
    {
        using var db = new TestDbFactory();
        SeedTwoTenants(db.Context);
        var (audit, tenant) = Mocks(tenantId: 1);
        var ctrl = new TramTronController(db.Context, audit.Object, tenant.Object, MakeCache(), LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };

        var result = await ctrl.Index();

        var view = result.Should().BeOfType<ViewResult>().Subject;
        var items = view.Model.Should().BeAssignableTo<List<TramTronViewModel>>().Subject;
        items.Should().HaveCount(2); // stations 1, 2
        items.Should().NotContain(i => i.MATRAM == 3);
    }

    [Fact]
    public async Task TramTron_Edit_CrossTenant_NotFound()
    {
        using var db = new TestDbFactory();
        SeedTwoTenants(db.Context);
        var (audit, tenant) = Mocks(tenantId: 1);
        var ctrl = new TramTronController(db.Context, audit.Object, tenant.Object, MakeCache(), LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };

        var result = await ctrl.Edit(3); // Tenant 2's station

        result.Should().BeOfType<NotFoundResult>();
    }

    [Fact]
    public async Task TramTron_Delete_CrossTenant_NotFound()
    {
        using var db = new TestDbFactory();
        SeedTwoTenants(db.Context);
        var (audit, tenant) = Mocks(tenantId: 1);
        var ctrl = new TramTronController(db.Context, audit.Object, tenant.Object, MakeCache(), LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };

        var result = await ctrl.Delete(3);

        result.Should().BeOfType<NotFoundResult>();
        db.Context.McTramtrons.Should().HaveCount(3); // nothing deleted
    }

    // ══════════════════════════════════════════════════════════════════════
    //  SuperAdmin bypass — can access all tenants
    // ══════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task SuperAdmin_SeesAllTenantData()
    {
        using var db = new TestDbFactory();
        SeedTwoTenants(db.Context);
        var (audit, tenant) = Mocks(tenantId: 1, isSuperAdmin: true);

        // KhachHang
        var khCtrl = new KhachHangController(db.Context, audit.Object, tenant.Object, LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };
        var khResult = await khCtrl.Index();
        var khItems = (khResult as ViewResult)!.Model as List<KhachHangViewModel>;
        khItems.Should().HaveCount(2);

        // TramTron
        var ttCtrl = new TramTronController(db.Context, audit.Object, tenant.Object, MakeCache(), LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };
        var ttResult = await ttCtrl.Index();
        var ttItems = (ttResult as ViewResult)!.Model as List<TramTronViewModel>;
        ttItems.Should().HaveCount(3);
    }
}
