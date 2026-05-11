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
/// Tests duplicate validation, whitespace trim, and auto-generated sequential codes
/// for all 4 danh mục controllers: KhachHang, DuAn, PhuGia, Xe.
/// </summary>
public class DanhMucValidationTests
{
    // ── Shared helpers ──

    private static (Mock<IAuditService> audit, Mock<ITenantContext> tenant) CreateMocks(int tenantId = 1)
    {
        var audit = new Mock<IAuditService>();
        audit.Setup(a => a.LogAsync(
                It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(),
                It.IsAny<object>(), It.IsAny<object>()))
            .Returns(Task.CompletedTask);

        var tenant = new Mock<ITenantContext>();
        tenant.Setup(t => t.IsSuperAdmin).Returns(true);
        tenant.Setup(t => t.TenantId).Returns(tenantId);
        return (audit, tenant);
    }

    private static TempDataDictionary MakeTempData()
        => new(new DefaultHttpContext(), Mock.Of<ITempDataProvider>());

    // ══════════════════════════════════════════════════════════════════════
    //  KhachHang
    // ══════════════════════════════════════════════════════════════════════

    #region KhachHang — Duplicate Validation

    [Fact]
    public async Task Create_KhachHang_DuplicateNameInSameStation_ReturnsValidationError()
    {
        using var db = new TestDbFactory();
        var (audit, tenant) = CreateMocks();
        db.Context.McKhachhangs.Add(new McKhachhang { TENKHACHHANG = "Công ty A", MATRAM = 1, MACHUTRAM = 1 });
        await db.Context.SaveChangesAsync();

        var ctrl = new KhachHangController(db.Context, audit.Object, tenant.Object, LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };
        var model = new KhachHangViewModel { TENKHACHHANG = "công ty a", MATRAM = 1 }; // case-insensitive

        var result = await ctrl.Create(model);

        result.Should().BeOfType<ViewResult>();
        ctrl.ModelState.IsValid.Should().BeFalse();
        ctrl.ModelState["TENKHACHHANG"]!.Errors.Should().ContainSingle()
            .Which.ErrorMessage.Should().Contain("đã tồn tại");
    }

    [Fact]
    public async Task Create_KhachHang_SameNameDifferentStation_Succeeds()
    {
        using var db = new TestDbFactory();
        var (audit, tenant) = CreateMocks();
        db.Context.McKhachhangs.Add(new McKhachhang { TENKHACHHANG = "Công ty A", MATRAM = 1, MACHUTRAM = 1 });
        await db.Context.SaveChangesAsync();

        var ctrl = new KhachHangController(db.Context, audit.Object, tenant.Object, LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };
        var model = new KhachHangViewModel { TENKHACHHANG = "Công ty A", MATRAM = 2 };

        var result = await ctrl.Create(model);

        result.Should().BeOfType<RedirectToActionResult>();
    }

    [Fact]
    public async Task Edit_KhachHang_KeepingSameName_Succeeds()
    {
        using var db = new TestDbFactory();
        var (audit, tenant) = CreateMocks();
        var entity = new McKhachhang { TENKHACHHANG = "Công ty A", MATRAM = 1, MACHUTRAM = 1, MAKHACHHANG = 1 };
        db.Context.McKhachhangs.Add(entity);
        await db.Context.SaveChangesAsync();

        var ctrl = new KhachHangController(db.Context, audit.Object, tenant.Object, LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };
        var model = new KhachHangViewModel { MAKH = entity.MAKH, TENKHACHHANG = "Công ty A", MATRAM = 1 };

        var result = await ctrl.Edit(model);

        result.Should().BeOfType<RedirectToActionResult>();
    }

    [Fact]
    public async Task Edit_KhachHang_DuplicateNameOfOtherEntity_ReturnsValidationError()
    {
        using var db = new TestDbFactory();
        var (audit, tenant) = CreateMocks();
        var e1 = new McKhachhang { TENKHACHHANG = "Công ty A", MATRAM = 1, MACHUTRAM = 1, MAKHACHHANG = 1 };
        var e2 = new McKhachhang { TENKHACHHANG = "Công ty B", MATRAM = 1, MACHUTRAM = 1, MAKHACHHANG = 2 };
        db.Context.McKhachhangs.AddRange(e1, e2);
        await db.Context.SaveChangesAsync();

        var ctrl = new KhachHangController(db.Context, audit.Object, tenant.Object, LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };
        // Try to rename B to A
        var model = new KhachHangViewModel { MAKH = e2.MAKH, TENKHACHHANG = "Công ty A", MATRAM = 1 };

        var result = await ctrl.Edit(model);

        result.Should().BeOfType<ViewResult>();
        ctrl.ModelState.IsValid.Should().BeFalse();
    }

    #endregion

    #region KhachHang — Trim

    [Fact]
    public async Task Create_KhachHang_TrimsWhitespace()
    {
        using var db = new TestDbFactory();
        var (audit, tenant) = CreateMocks();
        var ctrl = new KhachHangController(db.Context, audit.Object, tenant.Object, LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };
        var model = new KhachHangViewModel { TENKHACHHANG = "  Công ty A  ", DIACHI = "  123 Lê Lợi  ", MATRAM = 1 };

        await ctrl.Create(model);

        var saved = db.Context.McKhachhangs.Single();
        saved.TENKHACHHANG.Should().Be("Công ty A");
        saved.DIACHI.Should().Be("123 Lê Lợi");
    }

    #endregion

    #region KhachHang — Auto-Code

    [Fact]
    public async Task Create_KhachHang_AutoGeneratesCode_FirstInStation()
    {
        using var db = new TestDbFactory();
        var (audit, tenant) = CreateMocks();
        var ctrl = new KhachHangController(db.Context, audit.Object, tenant.Object, LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };

        await ctrl.Create(new KhachHangViewModel { TENKHACHHANG = "Công ty A", MATRAM = 1 });

        db.Context.McKhachhangs.Single().MAKHACHHANG.Should().Be(1);
    }

    [Fact]
    public async Task Create_KhachHang_AutoGeneratesCode_Sequential()
    {
        using var db = new TestDbFactory();
        var (audit, tenant) = CreateMocks();
        db.Context.McKhachhangs.Add(new McKhachhang { TENKHACHHANG = "Existing", MATRAM = 1, MACHUTRAM = 1, MAKHACHHANG = 5 });
        await db.Context.SaveChangesAsync();

        var ctrl = new KhachHangController(db.Context, audit.Object, tenant.Object, LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };
        await ctrl.Create(new KhachHangViewModel { TENKHACHHANG = "New", MATRAM = 1 });

        db.Context.McKhachhangs.OrderByDescending(x => x.MAKHACHHANG).First().MAKHACHHANG.Should().Be(6);
    }

    [Fact]
    public async Task Create_KhachHang_AutoCodePerStation()
    {
        using var db = new TestDbFactory();
        var (audit, tenant) = CreateMocks();
        db.Context.McKhachhangs.Add(new McKhachhang { TENKHACHHANG = "Station1", MATRAM = 1, MACHUTRAM = 1, MAKHACHHANG = 3 });
        await db.Context.SaveChangesAsync();

        var ctrl = new KhachHangController(db.Context, audit.Object, tenant.Object, LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };
        await ctrl.Create(new KhachHangViewModel { TENKHACHHANG = "Station2 Entity", MATRAM = 2 });

        // Station 2 should start at 1, not 4
        db.Context.McKhachhangs.Single(x => x.MATRAM == 2).MAKHACHHANG.Should().Be(1);
    }

    [Fact]
    public async Task Edit_KhachHang_PreservesExistingCode()
    {
        using var db = new TestDbFactory();
        var (audit, tenant) = CreateMocks();
        var entity = new McKhachhang { TENKHACHHANG = "Old Name", MATRAM = 1, MACHUTRAM = 1, MAKHACHHANG = 42 };
        db.Context.McKhachhangs.Add(entity);
        await db.Context.SaveChangesAsync();

        var ctrl = new KhachHangController(db.Context, audit.Object, tenant.Object, LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };
        await ctrl.Edit(new KhachHangViewModel { MAKH = entity.MAKH, TENKHACHHANG = "New Name", MATRAM = 1 });

        db.Context.McKhachhangs.Single().MAKHACHHANG.Should().Be(42);
    }

    #endregion

    #region KhachHang — Null station scoping

    [Fact]
    public async Task Create_KhachHang_NullStation_DuplicateDetected()
    {
        using var db = new TestDbFactory();
        var (audit, tenant) = CreateMocks();
        db.Context.McKhachhangs.Add(new McKhachhang { TENKHACHHANG = "NoStation", MATRAM = null, MACHUTRAM = 1 });
        await db.Context.SaveChangesAsync();

        var ctrl = new KhachHangController(db.Context, audit.Object, tenant.Object, LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };
        var result = await ctrl.Create(new KhachHangViewModel { TENKHACHHANG = "nostation", MATRAM = null });

        result.Should().BeOfType<ViewResult>();
        ctrl.ModelState.IsValid.Should().BeFalse();
    }

    #endregion

    // ══════════════════════════════════════════════════════════════════════
    //  DuAn
    // ══════════════════════════════════════════════════════════════════════

    #region DuAn — Duplicate Validation

    [Fact]
    public async Task Create_DuAn_DuplicateNameInSameStation_ReturnsValidationError()
    {
        using var db = new TestDbFactory();
        var (audit, tenant) = CreateMocks();
        db.Context.McDuans.Add(new McDuan { TENDUAN = "Dự Án Alpha", TENHANGMUC = "HM1", MATRAM = 1 });
        await db.Context.SaveChangesAsync();

        var ctrl = new DuAnController(db.Context, audit.Object, tenant.Object, LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };
        var model = new DuAnViewModel { TENDUAN = "dự án alpha", TENHANGMUC = "hm1", MATRAM = 1 };

        var result = await ctrl.Create(model);

        result.Should().BeOfType<ViewResult>();
        ctrl.ModelState.IsValid.Should().BeFalse();
        ctrl.ModelState["TENDUAN"]!.Errors.Should().ContainSingle()
            .Which.ErrorMessage.Should().Contain("đã tồn tại");
    }

    [Fact]
    public async Task Create_DuAn_SameNameDifferentStation_Succeeds()
    {
        using var db = new TestDbFactory();
        var (audit, tenant) = CreateMocks();
        db.Context.McDuans.Add(new McDuan { TENDUAN = "Dự Án Alpha", TENHANGMUC = "HM1", MATRAM = 1 });
        await db.Context.SaveChangesAsync();

        var ctrl = new DuAnController(db.Context, audit.Object, tenant.Object, LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };
        var model = new DuAnViewModel { TENDUAN = "Dự Án Alpha", TENHANGMUC = "HM1", MATRAM = 2 };

        var result = await ctrl.Create(model);

        result.Should().BeOfType<RedirectToActionResult>();
    }

    [Fact]
    public async Task Create_DuAn_SameNameDifferentHangMuc_Succeeds()
    {
        using var db = new TestDbFactory();
        var (audit, tenant) = CreateMocks();
        db.Context.McDuans.Add(new McDuan { TENDUAN = "Dự Án Alpha", TENHANGMUC = "HM1", MATRAM = 1 });
        await db.Context.SaveChangesAsync();

        var ctrl = new DuAnController(db.Context, audit.Object, tenant.Object, LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };
        // Same name, different hang muc → should be allowed
        var model = new DuAnViewModel { TENDUAN = "Dự Án Alpha", TENHANGMUC = "HM2", MATRAM = 1 };

        var result = await ctrl.Create(model);

        result.Should().BeOfType<RedirectToActionResult>();
    }

    [Fact]
    public async Task Edit_DuAn_KeepingSameName_Succeeds()
    {
        using var db = new TestDbFactory();
        var (audit, tenant) = CreateMocks();
        var entity = new McDuan { TENDUAN = "Dự Án Alpha", TENHANGMUC = "HM1", MATRAM = 1, MADA = 1 };
        db.Context.McDuans.Add(entity);
        await db.Context.SaveChangesAsync();

        var ctrl = new DuAnController(db.Context, audit.Object, tenant.Object, LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };
        var model = new DuAnViewModel { MADUAN = entity.MADUAN, TENDUAN = "Dự Án Alpha", TENHANGMUC = "HM1", MATRAM = 1 };

        var result = await ctrl.Edit(model);

        result.Should().BeOfType<RedirectToActionResult>();
    }

    [Fact]
    public async Task Edit_DuAn_DuplicateNameOfOtherEntity_ReturnsValidationError()
    {
        using var db = new TestDbFactory();
        var (audit, tenant) = CreateMocks();
        var e1 = new McDuan { TENDUAN = "Alpha", TENHANGMUC = "HM1", MATRAM = 1, MADA = 1 };
        var e2 = new McDuan { TENDUAN = "Beta", TENHANGMUC = "HM1", MATRAM = 1, MADA = 2 };
        db.Context.McDuans.AddRange(e1, e2);
        await db.Context.SaveChangesAsync();

        var ctrl = new DuAnController(db.Context, audit.Object, tenant.Object, LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };
        var model = new DuAnViewModel { MADUAN = e2.MADUAN, TENDUAN = "Alpha", TENHANGMUC = "HM1", MATRAM = 1 };

        var result = await ctrl.Edit(model);

        result.Should().BeOfType<ViewResult>();
        ctrl.ModelState.IsValid.Should().BeFalse();
    }

    [Fact]
    public async Task Create_DuAn_NullHangMuc_TreatedAsEmptyForDuplicate()
    {
        using var db = new TestDbFactory();
        var (audit, tenant) = CreateMocks();
        // Existing with null TENHANGMUC
        db.Context.McDuans.Add(new McDuan { TENDUAN = "Alpha", TENHANGMUC = null, MATRAM = 1 });
        await db.Context.SaveChangesAsync();

        var ctrl = new DuAnController(db.Context, audit.Object, tenant.Object, LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };
        // New with null TENHANGMUC → should detect duplicate
        var model = new DuAnViewModel { TENDUAN = "Alpha", TENHANGMUC = null, MATRAM = 1 };

        var result = await ctrl.Create(model);

        result.Should().BeOfType<ViewResult>();
        ctrl.ModelState.IsValid.Should().BeFalse();
    }

    #endregion

    #region DuAn — Trim

    [Fact]
    public async Task Create_DuAn_TrimsWhitespace()
    {
        using var db = new TestDbFactory();
        var (audit, tenant) = CreateMocks();
        var ctrl = new DuAnController(db.Context, audit.Object, tenant.Object, LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };
        var model = new DuAnViewModel
        {
            TENDUAN = "  Alpha  ",
            DIADIEMXD = "  123 ABC  ",
            TENHANGMUC = "  HM1  ",
            MATRAM = 1
        };

        await ctrl.Create(model);

        var saved = db.Context.McDuans.Single();
        saved.TENDUAN.Should().Be("Alpha");
        saved.DIADIEMXD.Should().Be("123 ABC");
        saved.TENHANGMUC.Should().Be("HM1");
    }

    #endregion

    #region DuAn — Auto-Code

    [Fact]
    public async Task Create_DuAn_AutoGeneratesCode_FirstInStation()
    {
        using var db = new TestDbFactory();
        var (audit, tenant) = CreateMocks();
        var ctrl = new DuAnController(db.Context, audit.Object, tenant.Object, LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };

        await ctrl.Create(new DuAnViewModel { TENDUAN = "Alpha", MATRAM = 1 });

        db.Context.McDuans.Single().MADA.Should().Be(1);
    }

    [Fact]
    public async Task Create_DuAn_AutoGeneratesCode_Sequential()
    {
        using var db = new TestDbFactory();
        var (audit, tenant) = CreateMocks();
        db.Context.McDuans.Add(new McDuan { TENDUAN = "Existing", MATRAM = 1, MADA = 5 });
        await db.Context.SaveChangesAsync();

        var ctrl = new DuAnController(db.Context, audit.Object, tenant.Object, LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };
        await ctrl.Create(new DuAnViewModel { TENDUAN = "New", MATRAM = 1 });

        db.Context.McDuans.OrderByDescending(x => x.MADA).First().MADA.Should().Be(6);
    }

    [Fact]
    public async Task Create_DuAn_AutoCodePerStation()
    {
        using var db = new TestDbFactory();
        var (audit, tenant) = CreateMocks();
        db.Context.McDuans.Add(new McDuan { TENDUAN = "Station1", MATRAM = 1, MADA = 3 });
        await db.Context.SaveChangesAsync();

        var ctrl = new DuAnController(db.Context, audit.Object, tenant.Object, LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };
        await ctrl.Create(new DuAnViewModel { TENDUAN = "Station2 Entity", MATRAM = 2 });

        db.Context.McDuans.Single(x => x.MATRAM == 2).MADA.Should().Be(1);
    }

    [Fact]
    public async Task Edit_DuAn_PreservesExistingCode()
    {
        using var db = new TestDbFactory();
        var (audit, tenant) = CreateMocks();
        var entity = new McDuan { TENDUAN = "Old", MATRAM = 1, MADA = 42 };
        db.Context.McDuans.Add(entity);
        await db.Context.SaveChangesAsync();

        var ctrl = new DuAnController(db.Context, audit.Object, tenant.Object, LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };
        await ctrl.Edit(new DuAnViewModel { MADUAN = entity.MADUAN, TENDUAN = "New Name", MATRAM = 1 });

        db.Context.McDuans.Single().MADA.Should().Be(42);
    }

    #endregion

    // ══════════════════════════════════════════════════════════════════════
    //  PhuGia
    // ══════════════════════════════════════════════════════════════════════

    #region PhuGia — Duplicate Validation

    [Fact]
    public async Task Create_PhuGia_DuplicateNameInSameStation_ReturnsValidationError()
    {
        using var db = new TestDbFactory();
        var (audit, tenant) = CreateMocks();
        db.Context.McPhugias.Add(new McPhugia { TENPG = "Phụ Gia X", MATRAM = 1 });
        await db.Context.SaveChangesAsync();

        var ctrl = new PhuGiaController(db.Context, audit.Object, tenant.Object, LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };
        var model = new PhuGiaViewModel { TENPG = "phụ gia x", MATRAM = 1 };

        var result = await ctrl.Create(model);

        result.Should().BeOfType<ViewResult>();
        ctrl.ModelState.IsValid.Should().BeFalse();
        ctrl.ModelState["TENPG"]!.Errors.Should().ContainSingle()
            .Which.ErrorMessage.Should().Contain("đã tồn tại");
    }

    [Fact]
    public async Task Create_PhuGia_SameNameDifferentStation_Succeeds()
    {
        using var db = new TestDbFactory();
        var (audit, tenant) = CreateMocks();
        db.Context.McPhugias.Add(new McPhugia { TENPG = "Phụ Gia X", MATRAM = 1 });
        await db.Context.SaveChangesAsync();

        var ctrl = new PhuGiaController(db.Context, audit.Object, tenant.Object, LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };
        var model = new PhuGiaViewModel { TENPG = "Phụ Gia X", MATRAM = 2 };

        var result = await ctrl.Create(model);

        result.Should().BeOfType<RedirectToActionResult>();
    }

    [Fact]
    public async Task Edit_PhuGia_KeepingSameName_Succeeds()
    {
        using var db = new TestDbFactory();
        var (audit, tenant) = CreateMocks();
        var entity = new McPhugia { TENPG = "Phụ Gia X", MATRAM = 1, MAPHUGIA = 1 };
        db.Context.McPhugias.Add(entity);
        await db.Context.SaveChangesAsync();

        var ctrl = new PhuGiaController(db.Context, audit.Object, tenant.Object, LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };
        var model = new PhuGiaViewModel { MAPG = entity.MAPG, TENPG = "Phụ Gia X", MATRAM = 1 };

        var result = await ctrl.Edit(model);

        result.Should().BeOfType<RedirectToActionResult>();
    }

    [Fact]
    public async Task Edit_PhuGia_DuplicateNameOfOtherEntity_ReturnsValidationError()
    {
        using var db = new TestDbFactory();
        var (audit, tenant) = CreateMocks();
        var e1 = new McPhugia { TENPG = "Alpha", MATRAM = 1, MAPHUGIA = 1 };
        var e2 = new McPhugia { TENPG = "Beta", MATRAM = 1, MAPHUGIA = 2 };
        db.Context.McPhugias.AddRange(e1, e2);
        await db.Context.SaveChangesAsync();

        var ctrl = new PhuGiaController(db.Context, audit.Object, tenant.Object, LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };
        var model = new PhuGiaViewModel { MAPG = e2.MAPG, TENPG = "Alpha", MATRAM = 1 };

        var result = await ctrl.Edit(model);

        result.Should().BeOfType<ViewResult>();
        ctrl.ModelState.IsValid.Should().BeFalse();
    }

    #endregion

    #region PhuGia — Trim

    [Fact]
    public async Task Create_PhuGia_TrimsWhitespace()
    {
        using var db = new TestDbFactory();
        var (audit, tenant) = CreateMocks();
        var ctrl = new PhuGiaController(db.Context, audit.Object, tenant.Object, LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };
        var model = new PhuGiaViewModel { TENPG = "  Alpha  ", MATRAM = 1 };

        await ctrl.Create(model);

        db.Context.McPhugias.Single().TENPG.Should().Be("Alpha");
    }

    #endregion

    #region PhuGia — Auto-Code

    [Fact]
    public async Task Create_PhuGia_AutoGeneratesCode_FirstInStation()
    {
        using var db = new TestDbFactory();
        var (audit, tenant) = CreateMocks();
        var ctrl = new PhuGiaController(db.Context, audit.Object, tenant.Object, LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };

        await ctrl.Create(new PhuGiaViewModel { TENPG = "Alpha", MATRAM = 1 });

        db.Context.McPhugias.Single().MAPHUGIA.Should().Be(1);
    }

    [Fact]
    public async Task Create_PhuGia_AutoGeneratesCode_Sequential()
    {
        using var db = new TestDbFactory();
        var (audit, tenant) = CreateMocks();
        db.Context.McPhugias.Add(new McPhugia { TENPG = "Existing", MATRAM = 1, MAPHUGIA = 5 });
        await db.Context.SaveChangesAsync();

        var ctrl = new PhuGiaController(db.Context, audit.Object, tenant.Object, LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };
        await ctrl.Create(new PhuGiaViewModel { TENPG = "New", MATRAM = 1 });

        db.Context.McPhugias.OrderByDescending(x => x.MAPHUGIA).First().MAPHUGIA.Should().Be(6);
    }

    [Fact]
    public async Task Create_PhuGia_AutoCodePerStation()
    {
        using var db = new TestDbFactory();
        var (audit, tenant) = CreateMocks();
        db.Context.McPhugias.Add(new McPhugia { TENPG = "Station1", MATRAM = 1, MAPHUGIA = 3 });
        await db.Context.SaveChangesAsync();

        var ctrl = new PhuGiaController(db.Context, audit.Object, tenant.Object, LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };
        await ctrl.Create(new PhuGiaViewModel { TENPG = "Station2 Entity", MATRAM = 2 });

        db.Context.McPhugias.Single(x => x.MATRAM == 2).MAPHUGIA.Should().Be(1);
    }

    [Fact]
    public async Task Edit_PhuGia_PreservesExistingCode()
    {
        using var db = new TestDbFactory();
        var (audit, tenant) = CreateMocks();
        var entity = new McPhugia { TENPG = "Old", MATRAM = 1, MAPHUGIA = 42 };
        db.Context.McPhugias.Add(entity);
        await db.Context.SaveChangesAsync();

        var ctrl = new PhuGiaController(db.Context, audit.Object, tenant.Object, LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };
        await ctrl.Edit(new PhuGiaViewModel { MAPG = entity.MAPG, TENPG = "New Name", MATRAM = 1 });

        db.Context.McPhugias.Single().MAPHUGIA.Should().Be(42);
    }

    #endregion

    // ══════════════════════════════════════════════════════════════════════
    //  Xe
    // ══════════════════════════════════════════════════════════════════════

    #region Xe — Duplicate Validation

    [Fact]
    public async Task Create_Xe_DuplicateNameInSameStation_ReturnsValidationError()
    {
        using var db = new TestDbFactory();
        var (audit, tenant) = CreateMocks();
        db.Context.McXes.Add(new McXe { BIENSO = "51A-12345", MATRAM = 1, MACHUTRAM = 1 });
        await db.Context.SaveChangesAsync();

        var ctrl = new XeController(db.Context, audit.Object, tenant.Object, LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };
        var model = new XeViewModel { BIENSO = "51a-12345", MATRAM = 1 }; // case-insensitive

        var result = await ctrl.Create(model);

        result.Should().BeOfType<ViewResult>();
        ctrl.ModelState.IsValid.Should().BeFalse();
        ctrl.ModelState["BIENSO"]!.Errors.Should().ContainSingle()
            .Which.ErrorMessage.Should().Contain("đã tồn tại");
    }

    [Fact]
    public async Task Create_Xe_SameNameDifferentStation_Succeeds()
    {
        using var db = new TestDbFactory();
        var (audit, tenant) = CreateMocks();
        db.Context.McXes.Add(new McXe { BIENSO = "51A-12345", MATRAM = 1, MACHUTRAM = 1 });
        await db.Context.SaveChangesAsync();

        var ctrl = new XeController(db.Context, audit.Object, tenant.Object, LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };
        var model = new XeViewModel { BIENSO = "51A-12345", MATRAM = 2 };

        var result = await ctrl.Create(model);

        result.Should().BeOfType<RedirectToActionResult>();
    }

    [Fact]
    public async Task Edit_Xe_KeepingSameName_Succeeds()
    {
        using var db = new TestDbFactory();
        var (audit, tenant) = CreateMocks();
        var entity = new McXe { BIENSO = "51A-12345", MATRAM = 1, MACHUTRAM = 1, MABX = 1 };
        db.Context.McXes.Add(entity);
        await db.Context.SaveChangesAsync();

        var ctrl = new XeController(db.Context, audit.Object, tenant.Object, LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };
        var model = new XeViewModel { MAXE = entity.MAXE, BIENSO = "51A-12345", MATRAM = 1 };

        var result = await ctrl.Edit(model);

        result.Should().BeOfType<RedirectToActionResult>();
    }

    [Fact]
    public async Task Edit_Xe_DuplicateNameOfOtherEntity_ReturnsValidationError()
    {
        using var db = new TestDbFactory();
        var (audit, tenant) = CreateMocks();
        var e1 = new McXe { BIENSO = "51A-111", MATRAM = 1, MACHUTRAM = 1, MABX = 1 };
        var e2 = new McXe { BIENSO = "51A-222", MATRAM = 1, MACHUTRAM = 1, MABX = 2 };
        db.Context.McXes.AddRange(e1, e2);
        await db.Context.SaveChangesAsync();

        var ctrl = new XeController(db.Context, audit.Object, tenant.Object, LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };
        var model = new XeViewModel { MAXE = e2.MAXE, BIENSO = "51A-111", MATRAM = 1 };

        var result = await ctrl.Edit(model);

        result.Should().BeOfType<ViewResult>();
        ctrl.ModelState.IsValid.Should().BeFalse();
    }

    #endregion

    #region Xe — Trim

    [Fact]
    public async Task Create_Xe_TrimsWhitespace()
    {
        using var db = new TestDbFactory();
        var (audit, tenant) = CreateMocks();
        var ctrl = new XeController(db.Context, audit.Object, tenant.Object, LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };
        var model = new XeViewModel { BIENSO = "  51A-12345  ", TENLAIXE = "  Nguyễn Văn A  ", MATRAM = 1 };

        await ctrl.Create(model);

        var saved = db.Context.McXes.Single();
        saved.BIENSO.Should().Be("51A-12345");
        saved.TENLAIXE.Should().Be("Nguyễn Văn A");
    }

    #endregion

    #region Xe — Auto-Code

    [Fact]
    public async Task Create_Xe_AutoGeneratesCode_FirstInStation()
    {
        using var db = new TestDbFactory();
        var (audit, tenant) = CreateMocks();
        var ctrl = new XeController(db.Context, audit.Object, tenant.Object, LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };

        await ctrl.Create(new XeViewModel { BIENSO = "51A-12345", MATRAM = 1 });

        db.Context.McXes.Single().MABX.Should().Be(1);
    }

    [Fact]
    public async Task Create_Xe_AutoGeneratesCode_Sequential()
    {
        using var db = new TestDbFactory();
        var (audit, tenant) = CreateMocks();
        db.Context.McXes.Add(new McXe { BIENSO = "Existing", MATRAM = 1, MACHUTRAM = 1, MABX = 5 });
        await db.Context.SaveChangesAsync();

        var ctrl = new XeController(db.Context, audit.Object, tenant.Object, LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };
        await ctrl.Create(new XeViewModel { BIENSO = "New Plate", MATRAM = 1 });

        db.Context.McXes.OrderByDescending(x => x.MABX).First().MABX.Should().Be(6);
    }

    [Fact]
    public async Task Create_Xe_AutoCodePerStation()
    {
        using var db = new TestDbFactory();
        var (audit, tenant) = CreateMocks();
        db.Context.McXes.Add(new McXe { BIENSO = "Station1", MATRAM = 1, MACHUTRAM = 1, MABX = 3 });
        await db.Context.SaveChangesAsync();

        var ctrl = new XeController(db.Context, audit.Object, tenant.Object, LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };
        await ctrl.Create(new XeViewModel { BIENSO = "Station2 Plate", MATRAM = 2 });

        db.Context.McXes.Single(x => x.MATRAM == 2).MABX.Should().Be(1);
    }

    [Fact]
    public async Task Edit_Xe_PreservesExistingCode()
    {
        using var db = new TestDbFactory();
        var (audit, tenant) = CreateMocks();
        var entity = new McXe { BIENSO = "Old Plate", MATRAM = 1, MACHUTRAM = 1, MABX = 42 };
        db.Context.McXes.Add(entity);
        await db.Context.SaveChangesAsync();

        var ctrl = new XeController(db.Context, audit.Object, tenant.Object, LocalizerHelper.CreateMock<SharedResources>()) { TempData = MakeTempData() };
        await ctrl.Edit(new XeViewModel { MAXE = entity.MAXE, BIENSO = "New Plate", MATRAM = 1 });

        db.Context.McXes.Single().MABX.Should().Be(42);
    }

    #endregion
}
