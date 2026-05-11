using VPCP.Core.Entities.Legacy;
using VPCP.Core.Interfaces;
using VPCP.Infrastructure.Data;
using VPCP.Tests.Helpers;
using VPCP.Web.Controllers;
using VPCP.Web.Models;
using VPCP.Web.Services;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Moq;

namespace VPCP.Tests.Unit.Controllers;

/// <summary>
/// Tests for PhieuXuatController filter/search functionality:
/// - Date range filtering (fromDate / toDate)
/// - Text filters (bienSo, laiXe, khachHang)
/// - Combined filters
/// - Edge cases (empty strings, whitespace, reversed dates)
/// - Backward compat with legacy 'date' param
/// </summary>
public class PhieuXuatFilterTests
{
    private static PhieuXuatController CreateController(AppDbContext db, ITenantContext tenantContext)
    {
        var docxService = new Mock<IDocxExportService>();
        var env = new Mock<IWebHostEnvironment>();
        env.Setup(e => e.WebRootPath).Returns(Path.GetTempPath());
        return new PhieuXuatController(db, tenantContext, docxService.Object, env.Object, Mock.Of<IAuditService>());
    }

    private static Mock<ITenantContext> SuperAdmin()
    {
        var t = new Mock<ITenantContext>();
        t.Setup(x => x.IsSuperAdmin).Returns(true);
        t.Setup(x => x.StationId).Returns((int?)null);
        return t;
    }

    private static Mock<ITenantContext> TenantWithStation(int tenantId, int stationId)
    {
        var t = new Mock<ITenantContext>();
        t.Setup(x => x.IsSuperAdmin).Returns(false);
        t.Setup(x => x.IsTenantAdmin).Returns(true);
        t.Setup(x => x.TenantId).Returns(tenantId);
        t.Setup(x => x.StationId).Returns(stationId);
        t.Setup(x => x.StationName).Returns("Trạm Test");
        return t;
    }

    private static void SeedTestData(AppDbContext db)
    {
        var today = DateTime.Today;
        var yesterday = today.AddDays(-1);
        var twoDaysAgo = today.AddDays(-2);

        // Station
        db.McTramtrons.Add(new McTramtron { MATRAM = 1, MACHUTRAM = 1, TENTRAM = "Trạm 1" });

        // Lsdathang (order) records for KH lookup
        db.McLsdathangs.Add(new McLsdathang { STT = 100, TENKHACHHANG = "Công ty Alpha" });
        db.McLsdathangs.Add(new McLsdathang { STT = 200, TENKHACHHANG = "Công ty Beta" });
        db.McLsdathangs.Add(new McLsdathang { STT = 300, TENKHACHHANG = "Công ty Gamma" });

        // Tickets
        db.McLstrons.AddRange(
            new McLstron { STTLSTRON = 1, MALSTRON = 1, MATRAM = 1, BIENSO = "43C-12345", TENLAIXE = "Nguyễn Văn A", NGAYTRON = today, GIOBATDAU = today.AddHours(8), STTLSDATHANG = 100, TENMACBETONG = "M300" },
            new McLstron { STTLSTRON = 2, MALSTRON = 2, MATRAM = 1, BIENSO = "43C-67890", TENLAIXE = "Trần Văn B", NGAYTRON = today, GIOBATDAU = today.AddHours(9), STTLSDATHANG = 200, TENMACBETONG = "M400" },
            new McLstron { STTLSTRON = 3, MALSTRON = 3, MATRAM = 1, BIENSO = "51A-11111", TENLAIXE = "Lê Thị C", NGAYTRON = yesterday, GIOBATDAU = yesterday.AddHours(10), STTLSDATHANG = 100, TENMACBETONG = "M300" },
            new McLstron { STTLSTRON = 4, MALSTRON = 4, MATRAM = 1, BIENSO = "43C-12345", TENLAIXE = "Nguyễn Văn A", NGAYTRON = twoDaysAgo, GIOBATDAU = twoDaysAgo.AddHours(7), STTLSDATHANG = 300, TENMACBETONG = "M250" },
            // Sentinel row (should always be excluded)
            new McLstron { STTLSTRON = 999, MALSTRON = 1000000000, MATRAM = 1, BIENSO = "SENTINEL", NGAYTRON = today }
        );

        db.SaveChanges();
    }

    // ── Date range ──

    [Fact]
    public async Task Filter_TodayOnly_ReturnsTodayTickets()
    {
        using var db = new TestDbFactory();
        SeedTestData(db.Context);
        var ctrl = CreateController(db.Context, SuperAdmin().Object);

        var result = await ctrl.Index(fromDate: DateTime.Today, toDate: DateTime.Today);

        var view = result.Should().BeOfType<ViewResult>().Subject;
        var model = view.Model.Should().BeOfType<PhieuXuatIndexViewModel>().Subject;
        model.Items.Should().HaveCount(2);
        model.Items.Should().OnlyContain(i => i.BIENSO != "SENTINEL"); // sentinel excluded
    }

    [Fact]
    public async Task Filter_DateRange_ReturnsMultipleDays()
    {
        using var db = new TestDbFactory();
        SeedTestData(db.Context);
        var ctrl = CreateController(db.Context, SuperAdmin().Object);

        var result = await ctrl.Index(fromDate: DateTime.Today.AddDays(-2), toDate: DateTime.Today);

        var view = result.Should().BeOfType<ViewResult>().Subject;
        var model = view.Model.Should().BeOfType<PhieuXuatIndexViewModel>().Subject;
        model.Items.Should().HaveCount(4);
    }

    [Fact]
    public async Task Filter_ReversedDates_CorrectedAutomatically()
    {
        using var db = new TestDbFactory();
        SeedTestData(db.Context);
        var ctrl = CreateController(db.Context, SuperAdmin().Object);

        // toDate before fromDate — controller should correct
        var result = await ctrl.Index(fromDate: DateTime.Today, toDate: DateTime.Today.AddDays(-5));

        var view = result.Should().BeOfType<ViewResult>().Subject;
        var model = view.Model.Should().BeOfType<PhieuXuatIndexViewModel>().Subject;
        // Reversed dates are swapped → valid range
        model.FromDate.Should().BeOnOrBefore(model.ToDate);
    }

    [Fact]
    public async Task Filter_LegacyDateParam_StillWorks()
    {
        using var db = new TestDbFactory();
        SeedTestData(db.Context);
        var ctrl = CreateController(db.Context, SuperAdmin().Object);

        // Old URL style: ?date=2025-01-01
        var result = await ctrl.Index(date: DateTime.Today);

        var view = result.Should().BeOfType<ViewResult>().Subject;
        var model = view.Model.Should().BeOfType<PhieuXuatIndexViewModel>().Subject;
        model.Items.Should().HaveCount(2);
        model.SelectedDate.Should().Be(DateTime.Today); // backward compat
    }

    [Fact]
    public async Task Filter_NoParams_DefaultsToToday()
    {
        using var db = new TestDbFactory();
        SeedTestData(db.Context);
        var ctrl = CreateController(db.Context, SuperAdmin().Object);

        var result = await ctrl.Index();

        var view = result.Should().BeOfType<ViewResult>().Subject;
        var model = view.Model.Should().BeOfType<PhieuXuatIndexViewModel>().Subject;
        var firstOfMonth = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        model.FromDate.Should().Be(firstOfMonth);
        model.ToDate.Should().Be(DateTime.Today);
    }

    // ── Text filters ──

    [Fact]
    public async Task Filter_ByBienSo_PartialMatch()
    {
        using var db = new TestDbFactory();
        SeedTestData(db.Context);
        var ctrl = CreateController(db.Context, SuperAdmin().Object);

        var result = await ctrl.Index(fromDate: DateTime.Today.AddDays(-5), toDate: DateTime.Today, bienSo: "43C");

        var view = result.Should().BeOfType<ViewResult>().Subject;
        var model = view.Model.Should().BeOfType<PhieuXuatIndexViewModel>().Subject;
        model.Items.Should().OnlyContain(i => i.BIENSO!.Contains("43C"));
        model.FilterBienSo.Should().Be("43C");
    }

    [Fact]
    public async Task Filter_ByLaiXe_PartialMatch()
    {
        using var db = new TestDbFactory();
        SeedTestData(db.Context);
        var ctrl = CreateController(db.Context, SuperAdmin().Object);

        var result = await ctrl.Index(fromDate: DateTime.Today.AddDays(-5), toDate: DateTime.Today, laiXe: "Nguyễn");

        var view = result.Should().BeOfType<ViewResult>().Subject;
        var model = view.Model.Should().BeOfType<PhieuXuatIndexViewModel>().Subject;
        model.Items.Should().OnlyContain(i => i.TENLAIXE!.Contains("Nguyễn"));
    }

    [Fact]
    public async Task Filter_ByKhachHang_PartialMatch()
    {
        using var db = new TestDbFactory();
        SeedTestData(db.Context);
        var ctrl = CreateController(db.Context, SuperAdmin().Object);

        var result = await ctrl.Index(fromDate: DateTime.Today.AddDays(-5), toDate: DateTime.Today, khachHang: "Alpha");

        var view = result.Should().BeOfType<ViewResult>().Subject;
        var model = view.Model.Should().BeOfType<PhieuXuatIndexViewModel>().Subject;
        model.Items.Should().OnlyContain(i => i.TENKHACHHANG == "Công ty Alpha");
    }

    [Fact]
    public async Task Filter_CombinedDateAndText_NarrowsResults()
    {
        using var db = new TestDbFactory();
        SeedTestData(db.Context);
        var ctrl = CreateController(db.Context, SuperAdmin().Object);

        // 43C-12345 appears today AND 2 days ago, but only today if we restrict dates
        var result = await ctrl.Index(fromDate: DateTime.Today, toDate: DateTime.Today, bienSo: "43C-12345");

        var view = result.Should().BeOfType<ViewResult>().Subject;
        var model = view.Model.Should().BeOfType<PhieuXuatIndexViewModel>().Subject;
        model.Items.Should().HaveCount(1);
    }

    [Fact]
    public async Task Filter_WhitespaceOnly_IgnoredAsNoFilter()
    {
        using var db = new TestDbFactory();
        SeedTestData(db.Context);
        var ctrl = CreateController(db.Context, SuperAdmin().Object);

        var result = await ctrl.Index(fromDate: DateTime.Today, toDate: DateTime.Today, bienSo: "   ", laiXe: "  ");

        var view = result.Should().BeOfType<ViewResult>().Subject;
        var model = view.Model.Should().BeOfType<PhieuXuatIndexViewModel>().Subject;
        model.Items.Should().HaveCount(2); // no filter applied
    }

    [Fact]
    public async Task Filter_NoMatch_ReturnsEmpty()
    {
        using var db = new TestDbFactory();
        SeedTestData(db.Context);
        var ctrl = CreateController(db.Context, SuperAdmin().Object);

        var result = await ctrl.Index(fromDate: DateTime.Today.AddDays(-5), toDate: DateTime.Today, bienSo: "NONEXISTENT");

        var view = result.Should().BeOfType<ViewResult>().Subject;
        var model = view.Model.Should().BeOfType<PhieuXuatIndexViewModel>().Subject;
        model.Items.Should().BeEmpty();
    }

    // ── Sentinel exclusion ──

    [Fact]
    public async Task Filter_SentinelAlwaysExcluded()
    {
        using var db = new TestDbFactory();
        SeedTestData(db.Context);
        var ctrl = CreateController(db.Context, SuperAdmin().Object);

        var result = await ctrl.Index(fromDate: DateTime.Today.AddDays(-10), toDate: DateTime.Today, bienSo: "SENTINEL");

        var view = result.Should().BeOfType<ViewResult>().Subject;
        var model = view.Model.Should().BeOfType<PhieuXuatIndexViewModel>().Subject;
        model.Items.Should().BeEmpty(); // MALSTRON = 1000000000 always excluded
    }

    // ── Station scoping with filters ──

    [Fact]
    public async Task Filter_StationScoped_OnlyReturnsStationData()
    {
        using var db = new TestDbFactory();

        db.Context.McTramtrons.AddRange(
            new McTramtron { MATRAM = 1, MACHUTRAM = 1, TENTRAM = "Trạm 1" },
            new McTramtron { MATRAM = 2, MACHUTRAM = 1, TENTRAM = "Trạm 2" }
        );
        db.Context.McLstrons.AddRange(
            new McLstron { STTLSTRON = 10, MALSTRON = 10, MATRAM = 1, BIENSO = "43C-111", NGAYTRON = DateTime.Today },
            new McLstron { STTLSTRON = 20, MALSTRON = 20, MATRAM = 2, BIENSO = "43C-222", NGAYTRON = DateTime.Today }
        );
        await db.Context.SaveChangesAsync();

        var tenant = TenantWithStation(1, 1);
        var ctrl = CreateController(db.Context, tenant.Object);

        var result = await ctrl.Index(fromDate: DateTime.Today, toDate: DateTime.Today);

        var view = result.Should().BeOfType<ViewResult>().Subject;
        var model = view.Model.Should().BeOfType<PhieuXuatIndexViewModel>().Subject;
        model.Items.Should().HaveCount(1);
        model.Items[0].BIENSO.Should().Be("43C-111");
    }
}
