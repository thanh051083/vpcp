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
/// Tests for DatHangController:
/// - Search/filter (khách hàng, dự án, date range)
/// - CRUD with ISSYNC/SYSCCHENGE null enforcement (K008)
/// - Tenant data isolation (station scoping)
/// - FindWithScope prevents cross-tenant access
/// - Create requires station selection
/// </summary>
public class DatHangControllerTests
{
    private static (Mock<IAuditService> audit, Mock<ITenantContext> tenant) CreateMocks(
        int tenantId = 1, bool isSuperAdmin = false, int? stationId = null)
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

    private static void SeedStationsAndOrders(AppDbContext db)
    {
        db.McTramtrons.AddRange(
            new McTramtron { MATRAM = 1, MACHUTRAM = 1, TENTRAM = "Trạm A" },
            new McTramtron { MATRAM = 2, MACHUTRAM = 1, TENTRAM = "Trạm B" },
            new McTramtron { MATRAM = 3, MACHUTRAM = 2, TENTRAM = "Trạm C (other tenant)" }
        );
        db.McKhachhangs.AddRange(
            new McKhachhang { MAKH = 1, TENKHACHHANG = "Công ty Alpha", MACHUTRAM = 1 },
            new McKhachhang { MAKH = 2, TENKHACHHANG = "Công ty Beta", MACHUTRAM = 1 }
        );
        db.McDuans.AddRange(
            new McDuan { MADUAN = 1, TENDUAN = "Dự án X", MATRAM = 1 },
            new McDuan { MADUAN = 2, TENDUAN = "Dự án Y", MATRAM = 2 }
        );
        db.McDathangs.AddRange(
            new McDathang { MADATHANG = 1, MAKH = 1, MADUAN = 1, MATRAM = 1, NGAYDATHANG = DateTime.Today, HOATDONG = true },
            new McDathang { MADATHANG = 2, MAKH = 2, MADUAN = 2, MATRAM = 2, NGAYDATHANG = DateTime.Today.AddDays(-1), HOATDONG = true },
            new McDathang { MADATHANG = 3, MAKH = null, MADUAN = null, MATRAM = 3, NGAYDATHANG = DateTime.Today, HOATDONG = true } // other tenant
        );
        db.SaveChanges();
    }

    // ── Index / Search filters ──

    #region Index filters

    [Fact]
    public async Task Index_NoFilter_ReturnsAllForTenant()
    {
        using var db = new TestDbFactory();
        SeedStationsAndOrders(db.Context);
        var (audit, tenant) = CreateMocks(tenantId: 1);
        var ctrl = new DatHangController(db.Context, audit.Object, tenant.Object, LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };

        var result = await ctrl.Index(null, null, null, null);

        var view = result.Should().BeOfType<ViewResult>().Subject;
        var items = view.Model.Should().BeAssignableTo<List<DatHangViewModel>>().Subject;
        // Tenant 1 owns station 1 and 2 → 2 orders
        items.Should().HaveCount(2);
        items.Should().NotContain(i => i.MATRAM == 3); // other tenant's data
    }

    [Fact]
    public async Task Index_StationFilter_OnlyReturnsStationOrders()
    {
        using var db = new TestDbFactory();
        SeedStationsAndOrders(db.Context);
        var (audit, tenant) = CreateMocks(tenantId: 1, stationId: 1);
        var ctrl = new DatHangController(db.Context, audit.Object, tenant.Object, LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };

        var result = await ctrl.Index(null, null, null, null);

        var view = result.Should().BeOfType<ViewResult>().Subject;
        var items = view.Model.Should().BeAssignableTo<List<DatHangViewModel>>().Subject;
        items.Should().HaveCount(1);
        items[0].MATRAM.Should().Be(1);
    }

    [Fact]
    public async Task Index_SuperAdmin_ReturnsAll()
    {
        using var db = new TestDbFactory();
        SeedStationsAndOrders(db.Context);
        var (audit, tenant) = CreateMocks(isSuperAdmin: true);
        var ctrl = new DatHangController(db.Context, audit.Object, tenant.Object, LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };

        var result = await ctrl.Index(null, null, null, null);

        var view = result.Should().BeOfType<ViewResult>().Subject;
        var items = view.Model.Should().BeAssignableTo<List<DatHangViewModel>>().Subject;
        items.Should().HaveCount(3); // all tenants
    }

    [Fact]
    public async Task Index_DateFilter_NarrowsByRange()
    {
        using var db = new TestDbFactory();
        SeedStationsAndOrders(db.Context);
        var (audit, tenant) = CreateMocks(tenantId: 1);
        var ctrl = new DatHangController(db.Context, audit.Object, tenant.Object, LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };

        // Only today
        var result = await ctrl.Index("custom", DateTime.Today, DateTime.Today);

        var view = result.Should().BeOfType<ViewResult>().Subject;
        var items = view.Model.Should().BeAssignableTo<List<DatHangViewModel>>().Subject;
        items.Should().HaveCount(1);
        items[0].NGAYDATHANG.Should().Be(DateTime.Today);
    }

    #endregion

    // ── CRUD ──

    #region Create

    [Fact]
    public async Task Create_RequiresStationSelection()
    {
        using var db = new TestDbFactory();
        SeedStationsAndOrders(db.Context);
        var (audit, tenant) = CreateMocks(tenantId: 1, stationId: null);
        var ctrl = new DatHangController(db.Context, audit.Object, tenant.Object, LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };

        var result = await ctrl.Create();

        result.Should().BeOfType<RedirectToActionResult>();
        ctrl.TempData["Warning"].Should().NotBeNull();
    }

    [Fact]
    public async Task Create_ValidOrder_NullsISSYNC()
    {
        using var db = new TestDbFactory();
        SeedStationsAndOrders(db.Context);
        var (audit, tenant) = CreateMocks(tenantId: 1, stationId: 1);
        var ctrl = new DatHangController(db.Context, audit.Object, tenant.Object, LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };

        var model = new DatHangFormViewModel
        {
            MAKH = 1,
            MATRAM = 1,
            NGAYDATHANG = DateTime.Today,
            HOATDONG = true
        };

        var result = await ctrl.Create(model);

        result.Should().BeOfType<RedirectToActionResult>();
        var saved = db.Context.McDathangs.OrderByDescending(d => d.MADATHANG).First();
        saved.ISSYNC.Should().BeNull(); // K008
        saved.SYSCCHENGE.Should().BeNull(); // K008
    }

    #endregion

    #region Edit

    [Fact]
    public async Task Edit_NullsISSYNC()
    {
        using var db = new TestDbFactory();
        SeedStationsAndOrders(db.Context);
        // Set ISSYNC to non-null to verify it gets cleared
        var entity = db.Context.McDathangs.First(d => d.MADATHANG == 1);
        entity.ISSYNC = true;
        entity.SYSCCHENGE = true;
        await db.Context.SaveChangesAsync();

        var (audit, tenant) = CreateMocks(tenantId: 1, stationId: 1);
        var ctrl = new DatHangController(db.Context, audit.Object, tenant.Object, LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };

        var model = new DatHangFormViewModel
        {
            MADATHANG = 1,
            MAKH = 1,
            MATRAM = 1,
            NGAYDATHANG = DateTime.Today,
            HOATDONG = true
        };

        var result = await ctrl.Edit(model);

        result.Should().BeOfType<RedirectToActionResult>();
        var updated = db.Context.McDathangs.First(d => d.MADATHANG == 1);
        updated.ISSYNC.Should().BeNull();
        updated.SYSCCHENGE.Should().BeNull();
    }

    #endregion

    // ── Tenant isolation ──

    #region Tenant isolation

    [Fact]
    public async Task Edit_CrossTenant_ReturnsNotFound()
    {
        using var db = new TestDbFactory();
        SeedStationsAndOrders(db.Context);
        // Tenant 1 tries to edit order belonging to tenant 2's station
        var (audit, tenant) = CreateMocks(tenantId: 1, stationId: 1);
        var ctrl = new DatHangController(db.Context, audit.Object, tenant.Object, LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };

        var result = await ctrl.Edit(3); // MADATHANG 3 belongs to station 3 (tenant 2)

        result.Should().BeOfType<NotFoundResult>();
    }

    [Fact]
    public async Task Delete_CrossTenant_ReturnsNotFound()
    {
        using var db = new TestDbFactory();
        SeedStationsAndOrders(db.Context);
        var (audit, tenant) = CreateMocks(tenantId: 1, stationId: 1);
        var ctrl = new DatHangController(db.Context, audit.Object, tenant.Object, LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };

        var result = await ctrl.Delete(3);

        result.Should().BeOfType<NotFoundResult>();
        db.Context.McDathangs.Should().HaveCount(3); // nothing deleted
    }

    [Fact]
    public async Task Delete_OwnTenant_Succeeds()
    {
        using var db = new TestDbFactory();
        SeedStationsAndOrders(db.Context);
        var (audit, tenant) = CreateMocks(tenantId: 1, stationId: 1);
        var ctrl = new DatHangController(db.Context, audit.Object, tenant.Object, LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };

        var result = await ctrl.Delete(1);

        result.Should().BeOfType<RedirectToActionResult>();
        db.Context.McDathangs.Should().HaveCount(2);
    }

    #endregion

    // ── UX-05 Tiến độ tests (Plan 03-01) ──

    private static void SeedOrdersForTienDo(AppDbContext db)
    {
        db.McTramtrons.Add(new McTramtron { MATRAM = 1, MACHUTRAM = 1, TENTRAM = "Trạm A" });
        db.McDathangs.AddRange(
            new McDathang { MADATHANG = 10, MATRAM = 1, METKHOIDATHANG = 100f, METKHOITICHLUY = 55f,  NGAYDATHANG = DateTime.Today, HOATDONG = true },  // expect 55%
            new McDathang { MADATHANG = 11, MATRAM = 1, METKHOIDATHANG = 0f,   METKHOITICHLUY = 10f,  NGAYDATHANG = DateTime.Today, HOATDONG = true },  // div-by-zero → null
            new McDathang { MADATHANG = 12, MATRAM = 1, METKHOIDATHANG = null, METKHOITICHLUY = 10f,  NGAYDATHANG = DateTime.Today, HOATDONG = true },  // null denom → null
            new McDathang { MADATHANG = 13, MATRAM = 1, METKHOIDATHANG = 100f, METKHOITICHLUY = 102f, NGAYDATHANG = DateTime.Today, HOATDONG = true }   // >100% — not capped
        );
        db.SaveChanges();
    }

    [Fact]
    public async Task Index_TienDo_FormulaOptionA_CorrectRatio()
    {
        using var db = new TestDbFactory();
        SeedOrdersForTienDo(db.Context);
        var (audit, tenant) = CreateMocks(tenantId: 1, stationId: 1);
        var ctrl = new DatHangController(db.Context, audit.Object, tenant.Object, LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };

        var result = await ctrl.Index(null, null, null, null);

        var items = result.Should().BeOfType<ViewResult>().Subject
            .Model.Should().BeAssignableTo<List<DatHangViewModel>>().Subject;
        var order = items.Single(i => i.MADATHANG == 10);
        order.TienDoPercent.Should().NotBeNull();
        order.TienDoPercent!.Value.Should().BeApproximately(55m, 0.1m);
    }

    [Fact]
    public async Task Index_TienDo_ZeroDenominator_ReturnsNull()
    {
        using var db = new TestDbFactory();
        SeedOrdersForTienDo(db.Context);
        var (audit, tenant) = CreateMocks(tenantId: 1, stationId: 1);
        var ctrl = new DatHangController(db.Context, audit.Object, tenant.Object, LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };

        var result = await ctrl.Index(null, null, null, null);

        var items = result.Should().BeOfType<ViewResult>().Subject
            .Model.Should().BeAssignableTo<List<DatHangViewModel>>().Subject;
        var order = items.Single(i => i.MADATHANG == 11);
        order.TienDoPercent.Should().BeNull();  // D-03: zero denominator → null, not Infinity
    }

    [Fact]
    public async Task Index_TienDo_NullDenominator_ReturnsNull()
    {
        using var db = new TestDbFactory();
        SeedOrdersForTienDo(db.Context);
        var (audit, tenant) = CreateMocks(tenantId: 1, stationId: 1);
        var ctrl = new DatHangController(db.Context, audit.Object, tenant.Object, LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };

        var result = await ctrl.Index(null, null, null, null);

        var items = result.Should().BeOfType<ViewResult>().Subject
            .Model.Should().BeAssignableTo<List<DatHangViewModel>>().Subject;
        var order = items.Single(i => i.MADATHANG == 12);
        order.TienDoPercent.Should().BeNull();  // D-03: null denominator → null
    }

    [Fact]
    public async Task Index_TienDo_OverOneHundredPercent_NotCapped()
    {
        using var db = new TestDbFactory();
        SeedOrdersForTienDo(db.Context);
        var (audit, tenant) = CreateMocks(tenantId: 1, stationId: 1);
        var ctrl = new DatHangController(db.Context, audit.Object, tenant.Object, LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };

        var result = await ctrl.Index(null, null, null, null);

        var items = result.Should().BeOfType<ViewResult>().Subject
            .Model.Should().BeAssignableTo<List<DatHangViewModel>>().Subject;
        var order = items.Single(i => i.MADATHANG == 13);
        order.TienDoPercent.Should().NotBeNull();
        order.TienDoPercent!.Value.Should().BeApproximately(102m, 0.1m);
        order.TienDoPercent!.Value.Should().BeGreaterThan(100m);  // D-02: NOT capped
    }
}
