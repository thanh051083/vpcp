using VPCP.Core.Constants;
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
using Microsoft.EntityFrameworkCore;
using Moq;

namespace VPCP.Tests.Unit.Controllers;

/// <summary>
/// Tests for CuaVatLieuController: CRUD, tenant scoping, Init seeding,
/// duplicate-name guard, delete-with-children guard, and TramTron sync mode persistence.
/// </summary>
public class CuaVatLieuControllerTests
{
    // ── Shared helpers ──

    private static (Mock<IAuditService> audit, Mock<ITenantContext> tenant) CreateMocks(
        int tenantId = 1, bool isSuperAdmin = false, int? stationId = null)
    {
        var audit = new Mock<IAuditService>();
        audit.Setup(a => a.LogAsync(
                It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(),
                It.IsAny<object>(), It.IsAny<object>()))
            .Returns(Task.CompletedTask);

        var tenant = new Mock<ITenantContext>();
        tenant.Setup(t => t.IsSuperAdmin).Returns(isSuperAdmin);
        tenant.Setup(t => t.TenantId).Returns(tenantId);
        tenant.Setup(t => t.StationId).Returns(stationId);
        return (audit, tenant);
    }

    private static TempDataDictionary MakeTempData()
        => new(new DefaultHttpContext(), Mock.Of<ITempDataProvider>());

    /// <summary>
    /// Seeds a station belonging to the given tenant and the 5 LoaiVL types needed by Init.
    /// Returns the station's MATRAM.
    /// </summary>
    private static async Task<int> SeedStationAndLoaiVlAsync(AppDbContext ctx, int tenantId = 1)
    {
        var station = new McTramtron { TENTRAM = "Station A", MACHUTRAM = tenantId };
        ctx.McTramtrons.Add(station);
        await ctx.SaveChangesAsync();

        ctx.McLoaivls.AddRange(
            new McLoaivl { TENLOAIVL = "CÁT" },
            new McLoaivl { TENLOAIVL = "ĐÁ" },
            new McLoaivl { TENLOAIVL = "XI MĂNG" },
            new McLoaivl { TENLOAIVL = "NƯỚC" },
            new McLoaivl { TENLOAIVL = "PHỤ GIA" });
        await ctx.SaveChangesAsync();

        return station.MATRAM;
    }

    // ══════════════════════════════════════════════════════════════════════
    //  Create
    // ══════════════════════════════════════════════════════════════════════

    #region Create

    [Fact]
    public async Task Create_ValidCuaVatLieu_SavesAndRedirects()
    {
        using var db = new TestDbFactory();
        var stationId = await SeedStationAndLoaiVlAsync(db.Context);
        var (audit, tenant) = CreateMocks(tenantId: 1, stationId: stationId);
        var ctrl = new CuaVatLieuController(db.Context, audit.Object, tenant.Object, LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };

        var model = new CuaVatLieuViewModel
        {
            MATRAM = stationId,
            TENCUAVL = "  Cát 1  ",
            MALOAIVL = db.Context.McLoaivls.First(l => l.TENLOAIVL == "CÁT").MALOAIVL,
            HESOCHUYEN = 1513.0,
            DONVITINH = "m3"
        };

        var result = await ctrl.Create(model);

        result.Should().BeOfType<RedirectToActionResult>();
        var saved = db.Context.McCuavls.Single();
        saved.TENCUAVL.Should().Be("Cát 1", "TENCUAVL should be trimmed");
        saved.MATRAM.Should().Be(stationId);
        saved.HESOCHUYEN.Should().Be(1513.0);
    }

    [Fact]
    public async Task Create_Get_DefaultDonViTinh_IsKg()
    {
        using var db = new TestDbFactory();
        var stationId = await SeedStationAndLoaiVlAsync(db.Context);
        var (audit, tenant) = CreateMocks(tenantId: 1, stationId: stationId);
        var ctrl = new CuaVatLieuController(db.Context, audit.Object, tenant.Object, LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };

        var result = await ctrl.Create(stationId: stationId);

        var view = result.Should().BeOfType<ViewResult>().Subject;
        var vm = view.Model.Should().BeOfType<CuaVatLieuViewModel>().Subject;
        vm.DONVITINH.Should().Be("kg", "UX-01 D-01: Create GET pre-fills DONVITINH with 'kg'");
        vm.MATRAM.Should().Be(stationId);
    }

    [Fact]
    public async Task Create_DuplicateName_SameStation_ReturnsValidationError()
    {
        using var db = new TestDbFactory();
        var stationId = await SeedStationAndLoaiVlAsync(db.Context);
        var (audit, tenant) = CreateMocks(tenantId: 1, stationId: stationId);

        db.Context.McCuavls.Add(new McCuavl { MATRAM = stationId, STTCUAVL = 1, TENCUAVL = "Cát 1" });
        await db.Context.SaveChangesAsync();

        var ctrl = new CuaVatLieuController(db.Context, audit.Object, tenant.Object, LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };
        var model = new CuaVatLieuViewModel
        {
            MATRAM = stationId,
            TENCUAVL = "cát 1" // case-insensitive duplicate
        };

        var result = await ctrl.Create(model);

        result.Should().BeOfType<ViewResult>();
        ctrl.ModelState.IsValid.Should().BeFalse();
        ctrl.ModelState["TENCUAVL"]!.Errors.Should().ContainSingle()
            .Which.ErrorMessage.Should().Contain("đã tồn tại");
    }

    [Fact]
    public async Task Create_SameName_DifferentStation_Succeeds()
    {
        using var db = new TestDbFactory();
        var stationId1 = await SeedStationAndLoaiVlAsync(db.Context, tenantId: 1);
        // Create a second station in the same tenant
        var station2 = new McTramtron { TENTRAM = "Station B", MACHUTRAM = 1 };
        db.Context.McTramtrons.Add(station2);
        await db.Context.SaveChangesAsync();
        var stationId2 = station2.MATRAM;

        db.Context.McCuavls.Add(new McCuavl { MATRAM = stationId1, STTCUAVL = 1, TENCUAVL = "Cát 1" });
        await db.Context.SaveChangesAsync();

        var (audit, tenant) = CreateMocks(tenantId: 1, stationId: stationId2);
        var ctrl = new CuaVatLieuController(db.Context, audit.Object, tenant.Object, LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };
        var model = new CuaVatLieuViewModel
        {
            MATRAM = stationId2,
            TENCUAVL = "Cát 1" // same name, different station — should succeed
        };

        var result = await ctrl.Create(model);

        result.Should().BeOfType<RedirectToActionResult>();
        db.Context.McCuavls.Count().Should().Be(2);
    }

    [Fact]
    public async Task Create_AutoAssigns_STTCUAVL()
    {
        using var db = new TestDbFactory();
        var stationId = await SeedStationAndLoaiVlAsync(db.Context);
        var (audit, tenant) = CreateMocks(tenantId: 1, stationId: stationId);

        // Seed one existing gate with STT=3
        db.Context.McCuavls.Add(new McCuavl { MATRAM = stationId, STTCUAVL = 3, TENCUAVL = "Existing" });
        await db.Context.SaveChangesAsync();

        var ctrl = new CuaVatLieuController(db.Context, audit.Object, tenant.Object, LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };
        var model = new CuaVatLieuViewModel
        {
            MATRAM = stationId,
            TENCUAVL = "New Gate"
        };

        await ctrl.Create(model);

        var newGate = db.Context.McCuavls.Single(c => c.TENCUAVL == "New Gate");
        newGate.STTCUAVL.Should().Be(4, "STTCUAVL should be max+1 within station");
    }

    #endregion

    // ══════════════════════════════════════════════════════════════════════
    //  Edit
    // ══════════════════════════════════════════════════════════════════════

    #region Edit

    [Fact]
    public async Task Edit_ValidUpdate_SavesAndRedirects()
    {
        using var db = new TestDbFactory();
        var stationId = await SeedStationAndLoaiVlAsync(db.Context);
        var (audit, tenant) = CreateMocks(tenantId: 1, stationId: stationId);

        var entity = new McCuavl
        {
            MATRAM = stationId,
            STTCUAVL = 1,
            TENCUAVL = "Old Name",
            HESOCHUYEN = 1.0,
            DONVITINH = "m3"
        };
        db.Context.McCuavls.Add(entity);
        await db.Context.SaveChangesAsync();

        var ctrl = new CuaVatLieuController(db.Context, audit.Object, tenant.Object, LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };
        var model = new CuaVatLieuViewModel
        {
            MACUAVL = entity.MACUAVL,
            MATRAM = stationId,
            STTCUAVL = 1,
            TENCUAVL = "New Name",
            HESOCHUYEN = 1500.0,
            DONVITINH = "kg"
        };

        var result = await ctrl.Edit(model);

        result.Should().BeOfType<RedirectToActionResult>();
        var updated = db.Context.McCuavls.Single();
        updated.TENCUAVL.Should().Be("New Name");
        updated.HESOCHUYEN.Should().Be(1500.0);
        updated.DONVITINH.Should().Be("kg");
    }

    [Fact]
    public async Task Edit_DuplicateName_ExcludesSelf()
    {
        using var db = new TestDbFactory();
        var stationId = await SeedStationAndLoaiVlAsync(db.Context);
        var (audit, tenant) = CreateMocks(tenantId: 1, stationId: stationId);

        var entity = new McCuavl { MATRAM = stationId, STTCUAVL = 1, TENCUAVL = "Cát 1" };
        db.Context.McCuavls.Add(entity);
        await db.Context.SaveChangesAsync();

        var ctrl = new CuaVatLieuController(db.Context, audit.Object, tenant.Object, LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };
        // Rename to same name (self) — should succeed
        var model = new CuaVatLieuViewModel
        {
            MACUAVL = entity.MACUAVL,
            MATRAM = stationId,
            STTCUAVL = 1,
            TENCUAVL = "Cát 1"
        };

        var result = await ctrl.Edit(model);

        result.Should().BeOfType<RedirectToActionResult>();
    }

    [Fact]
    public async Task Edit_CrossTenant_ReturnsNotFound()
    {
        using var db = new TestDbFactory();
        // Station belongs to tenant 2
        var station = new McTramtron { TENTRAM = "Other Tenant Station", MACHUTRAM = 2 };
        db.Context.McTramtrons.Add(station);
        await db.Context.SaveChangesAsync();

        var entity = new McCuavl { MATRAM = station.MATRAM, STTCUAVL = 1, TENCUAVL = "Gate X" };
        db.Context.McCuavls.Add(entity);
        await db.Context.SaveChangesAsync();

        // Current user is TenantAdmin for tenant 1
        var (audit, tenant) = CreateMocks(tenantId: 1, isSuperAdmin: false, stationId: station.MATRAM);
        var ctrl = new CuaVatLieuController(db.Context, audit.Object, tenant.Object, LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };
        var model = new CuaVatLieuViewModel
        {
            MACUAVL = entity.MACUAVL,
            MATRAM = station.MATRAM,
            STTCUAVL = 1,
            TENCUAVL = "Hacked"
        };

        var result = await ctrl.Edit(model);

        result.Should().BeOfType<NotFoundResult>();
    }

    #endregion

    // ══════════════════════════════════════════════════════════════════════
    //  Delete
    // ══════════════════════════════════════════════════════════════════════

    #region Delete

    [Fact]
    public async Task Delete_NoChildren_Succeeds()
    {
        using var db = new TestDbFactory();
        var stationId = await SeedStationAndLoaiVlAsync(db.Context);
        var (audit, tenant) = CreateMocks(tenantId: 1, stationId: stationId);

        var entity = new McCuavl { MATRAM = stationId, STTCUAVL = 1, TENCUAVL = "Gate" };
        db.Context.McCuavls.Add(entity);
        await db.Context.SaveChangesAsync();

        var ctrl = new CuaVatLieuController(db.Context, audit.Object, tenant.Object, LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };

        var result = await ctrl.Delete(entity.MACUAVL);

        result.Should().BeOfType<RedirectToActionResult>();
        db.Context.McCuavls.Should().BeEmpty();
    }

    [Fact]
    public async Task Delete_HasSoluongvl_ReturnsError()
    {
        using var db = new TestDbFactory();
        var stationId = await SeedStationAndLoaiVlAsync(db.Context);
        var (audit, tenant) = CreateMocks(tenantId: 1, stationId: stationId);

        var gate = new McCuavl { MATRAM = stationId, STTCUAVL = 1, TENCUAVL = "Gate With Child" };
        db.Context.McCuavls.Add(gate);
        await db.Context.SaveChangesAsync();

        // Add a McMacbetong so McSoluongvl can reference it
        var mac = new McMacbetong { MATRAM = stationId };
        db.Context.McMacbetongs.Add(mac);
        await db.Context.SaveChangesAsync();

        // Link gate to a McSoluongvl child
        db.Context.McSoluongvls.Add(new McSoluongvl
        {
            MAMACBETONG = mac.MAMACBETONG,
            MACUAVL = gate.MACUAVL,
            SOLUONG = 100f
        });
        await db.Context.SaveChangesAsync();

        var ctrl = new CuaVatLieuController(db.Context, audit.Object, tenant.Object, LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };

        var result = await ctrl.Delete(gate.MACUAVL);

        result.Should().BeOfType<RedirectToActionResult>();
        db.Context.McCuavls.Should().ContainSingle("gate should NOT be deleted");
        ctrl.TempData["Error"].Should().NotBeNull();
        ctrl.TempData["Error"]!.ToString().Should().Contain("CuaVatLieu_InUseCannotDelete");
    }

    [Fact]
    public async Task Delete_CrossTenant_ReturnsNotFound()
    {
        using var db = new TestDbFactory();
        // Gate's station belongs to tenant 2
        var station = new McTramtron { TENTRAM = "Other", MACHUTRAM = 2 };
        db.Context.McTramtrons.Add(station);
        await db.Context.SaveChangesAsync();

        var entity = new McCuavl { MATRAM = station.MATRAM, STTCUAVL = 1, TENCUAVL = "X" };
        db.Context.McCuavls.Add(entity);
        await db.Context.SaveChangesAsync();

        // TenantAdmin for tenant 1
        var (audit, tenant) = CreateMocks(tenantId: 1, isSuperAdmin: false);
        var ctrl = new CuaVatLieuController(db.Context, audit.Object, tenant.Object, LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };

        var result = await ctrl.Delete(entity.MACUAVL);

        result.Should().BeOfType<NotFoundResult>();
        db.Context.McCuavls.Should().ContainSingle("entity should still exist");
    }

    #endregion

    // ══════════════════════════════════════════════════════════════════════
    //  Init
    // ══════════════════════════════════════════════════════════════════════

    #region Init

    [Fact]
    public async Task Init_EmptyStation_Creates9Gates()
    {
        using var db = new TestDbFactory();
        var stationId = await SeedStationAndLoaiVlAsync(db.Context);
        var (audit, tenant) = CreateMocks(tenantId: 1, stationId: stationId);
        var ctrl = new CuaVatLieuController(db.Context, audit.Object, tenant.Object, LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };

        var result = await ctrl.Init(stationId);

        result.Should().BeOfType<RedirectToActionResult>();

        var gates = await db.Context.McCuavls
            .Where(c => c.MATRAM == stationId)
            .OrderBy(c => c.STTCUAVL)
            .ToListAsync();

        gates.Should().HaveCount(9);

        // Verify MALOAIVL resolved correctly by LoaiVL name
        var loaiLookup = await db.Context.McLoaivls.ToDictionaryAsync(l => l.TENLOAIVL!.Trim().ToUpper(), l => l.MALOAIVL);

        // Gate 1 & 2: CÁT
        gates[0].TENCUAVL.Should().Be("Cát 1");
        gates[0].MALOAIVL.Should().Be(loaiLookup["CÁT"]);
        gates[0].HESOCHUYEN.Should().Be(1513.0);
        gates[0].STTCUAVL.Should().Be(1);
        gates[1].MALOAIVL.Should().Be(loaiLookup["CÁT"]);

        // UX-01 D-03: Init assigns DONVITINH per bin — "kg" for bins 1-6,8-9; "lít" for bin 7 (Nước)
        gates[0].DONVITINH.Should().Be("kg", "Cát 1");
        gates[1].DONVITINH.Should().Be("kg", "Cát 2");
        gates[2].DONVITINH.Should().Be("kg", "Đá 1");
        gates[3].DONVITINH.Should().Be("kg", "Đá 2");
        gates[4].DONVITINH.Should().Be("kg", "Xi măng 1");
        gates[5].DONVITINH.Should().Be("kg", "Xi măng 2");
        gates[6].DONVITINH.Should().Be("lít", "Nước — 1 L ≈ 1 kg convention per D-03");
        gates[7].DONVITINH.Should().Be("kg", "Phụ gia 1");
        gates[8].DONVITINH.Should().Be("kg", "Phụ gia 2");

        // Gate 3 & 4: ĐÁ
        gates[2].TENCUAVL.Should().Be("Đá 1");
        gates[2].MALOAIVL.Should().Be(loaiLookup["ĐÁ"]);
        gates[2].HESOCHUYEN.Should().Be(1417.0);

        // Gate 5 & 6: XI MĂNG
        gates[4].MALOAIVL.Should().Be(loaiLookup["XI MĂNG"]);
        gates[4].HESOCHUYEN.Should().Be(1.0);

        // Gate 7: NƯỚC
        gates[6].TENCUAVL.Should().Be("Nước");
        gates[6].MALOAIVL.Should().Be(loaiLookup["NƯỚC"]);

        // Gate 8 & 9: PHỤ GIA
        gates[7].MALOAIVL.Should().Be(loaiLookup["PHỤ GIA"]);
        gates[8].TENCUAVL.Should().Be("Phụ gia 2");
        gates[8].STTCUAVL.Should().Be(9);
    }

    [Fact]
    public async Task Init_StationWithExistingGates_ReturnsError()
    {
        using var db = new TestDbFactory();
        var stationId = await SeedStationAndLoaiVlAsync(db.Context);
        var (audit, tenant) = CreateMocks(tenantId: 1, stationId: stationId);

        // Pre-seed one gate
        db.Context.McCuavls.Add(new McCuavl { MATRAM = stationId, STTCUAVL = 1, TENCUAVL = "Existing" });
        await db.Context.SaveChangesAsync();

        var ctrl = new CuaVatLieuController(db.Context, audit.Object, tenant.Object, LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };

        var result = await ctrl.Init(stationId);

        result.Should().BeOfType<RedirectToActionResult>();
        ctrl.TempData["Error"].Should().NotBeNull();
        ctrl.TempData["Error"]!.ToString().Should().Contain("CuaVatLieu_AlreadyHasBins");
        db.Context.McCuavls.Count().Should().Be(1, "no new gates should be created");
    }

    [Fact]
    public async Task Init_CrossTenant_ReturnsNotFound()
    {
        using var db = new TestDbFactory();
        // Station belongs to tenant 2
        var station = new McTramtron { TENTRAM = "Other", MACHUTRAM = 2 };
        db.Context.McTramtrons.Add(station);
        await db.Context.SaveChangesAsync();

        // TenantAdmin for tenant 1
        var (audit, tenant) = CreateMocks(tenantId: 1, isSuperAdmin: false);
        var ctrl = new CuaVatLieuController(db.Context, audit.Object, tenant.Object, LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };

        var result = await ctrl.Init(station.MATRAM);

        result.Should().BeOfType<NotFoundResult>();
    }

    #endregion

    // ══════════════════════════════════════════════════════════════════════
    //  Index — Tenant Scoping
    // ══════════════════════════════════════════════════════════════════════

    #region Index

    [Fact]
    public async Task Index_TenantAdmin_OnlySeesOwnStationGates()
    {
        using var db = new TestDbFactory();
        // Two stations: one for tenant 1, one for tenant 2
        var station1 = new McTramtron { TENTRAM = "Mine", MACHUTRAM = 1 };
        var station2 = new McTramtron { TENTRAM = "Other", MACHUTRAM = 2 };
        db.Context.McTramtrons.AddRange(station1, station2);
        await db.Context.SaveChangesAsync();

        db.Context.McCuavls.AddRange(
            new McCuavl { MATRAM = station1.MATRAM, STTCUAVL = 1, TENCUAVL = "My Gate" },
            new McCuavl { MATRAM = station2.MATRAM, STTCUAVL = 1, TENCUAVL = "Other Gate" });
        await db.Context.SaveChangesAsync();

        var (audit, tenant) = CreateMocks(tenantId: 1, isSuperAdmin: false, stationId: station1.MATRAM);
        var ctrl = new CuaVatLieuController(db.Context, audit.Object, tenant.Object, LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };

        var result = await ctrl.Index();

        var viewResult = result.Should().BeOfType<ViewResult>().Subject;
        var items = viewResult.Model.Should().BeAssignableTo<List<CuaVatLieuViewModel>>().Subject;
        items.Should().ContainSingle();
        items[0].TENCUAVL.Should().Be("My Gate");
    }

    [Fact]
    public async Task Index_SuperAdmin_SeesAllGates()
    {
        using var db = new TestDbFactory();
        var station1 = new McTramtron { TENTRAM = "S1", MACHUTRAM = 1 };
        var station2 = new McTramtron { TENTRAM = "S2", MACHUTRAM = 2 };
        db.Context.McTramtrons.AddRange(station1, station2);
        await db.Context.SaveChangesAsync();

        db.Context.McCuavls.AddRange(
            new McCuavl { MATRAM = station1.MATRAM, STTCUAVL = 1, TENCUAVL = "G1" },
            new McCuavl { MATRAM = station2.MATRAM, STTCUAVL = 1, TENCUAVL = "G2" });
        await db.Context.SaveChangesAsync();

        // SuperAdmin with station1 selected — Index filters by selected station, not all
        // But SuperAdmin can select any station, including cross-tenant ones
        var (audit, tenant) = CreateMocks(tenantId: 1, isSuperAdmin: true, stationId: station2.MATRAM);
        var ctrl = new CuaVatLieuController(db.Context, audit.Object, tenant.Object, LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };

        var result = await ctrl.Index();

        var viewResult = result.Should().BeOfType<ViewResult>().Subject;
        var items = viewResult.Model.Should().BeAssignableTo<List<CuaVatLieuViewModel>>().Subject;
        // SuperAdmin sees station2's gates (cross-tenant) because IsSuperAdmin bypasses tenant check
        items.Should().ContainSingle();
        items[0].TENCUAVL.Should().Be("G2");
    }

    #endregion

    // ══════════════════════════════════════════════════════════════════════
    //  KieuDongBo — Sync Mode Persistence (per-tenant)
    // ══════════════════════════════════════════════════════════════════════

    #region Sync Mode

    [Fact]
    public async Task KieuDongBo_Post_UpdatesAllTenantStations()
    {
        using var db = new TestDbFactory();
        var (audit, tenant) = CreateMocks(tenantId: 10);

        // Seed 2 stations for tenant 10
        db.Context.McTramtrons.AddRange(
            new VPCP.Core.Entities.Legacy.McTramtron { TENTRAM = "Station A", MACHUTRAM = 10, KIEUDONGBO = 0, KIEUDONGBOMAC = 0 },
            new VPCP.Core.Entities.Legacy.McTramtron { TENTRAM = "Station B", MACHUTRAM = 10, KIEUDONGBO = 0, KIEUDONGBOMAC = 0 }
        );
        db.Context.SaveChanges();

        var ctrl = new KieuDongBoController(db.Context, audit.Object, tenant.Object, LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };

        var model = new KieuDongBoViewModel { KIEUDONGBO = 1, KIEUDONGBOMAC = 2 };
        var result = await ctrl.Index(model);

        result.Should().BeOfType<RedirectToActionResult>();
        var stations = db.Context.McTramtrons.ToList();
        stations.Should().AllSatisfy(s =>
        {
            s.KIEUDONGBO.Should().Be(1);
            s.KIEUDONGBOMAC.Should().Be(2);
        });
    }

    #endregion
}
