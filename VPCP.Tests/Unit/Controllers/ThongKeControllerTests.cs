using VPCP.Core.Entities.Legacy;
using VPCP.Core.Interfaces;
using VPCP.Infrastructure.Data;
using VPCP.Tests.Helpers;
using VPCP.Web.Controllers;
using VPCP.Web.Models;
using VPCP.Web.Services;
using ClosedXML.Excel;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Moq;

namespace VPCP.Tests.Unit.Controllers;

/// <summary>
/// Tests for ThongKeController: station scoping (3 branches),
/// sentinel exclusion, date range filtering, optional text filters,
/// gate columns, and footer totals (m³ + gate).
/// </summary>
public class ThongKeControllerTests
{
    // ── Shared helpers ──

    private static Mock<ITenantContext> CreateTenantMock(
        int tenantId = 1, bool isSuperAdmin = false, bool isTenantAdmin = false,
        int? stationId = null, string? stationName = null)
    {
        var tenant = new Mock<ITenantContext>();
        tenant.Setup(t => t.TenantId).Returns(tenantId);
        tenant.Setup(t => t.IsSuperAdmin).Returns(isSuperAdmin);
        tenant.Setup(t => t.IsTenantAdmin).Returns(isTenantAdmin);
        tenant.Setup(t => t.StationId).Returns(stationId);
        tenant.Setup(t => t.StationName).Returns(stationName);
        return tenant;
    }

    private static ThongKeController CreateController(AppDbContext db, ITenantContext tenantContext)
    {
        return new ThongKeController(db, tenantContext, new ThongKeExcelService());
    }

    /// <summary>
    /// Seed a minimal McLstron ticket with optional Lsdathang.
    /// </summary>
    private static async Task SeedTicket(
        AppDbContext db,
        int sttlstron,
        int matram,
        int malstron,
        DateTime ngaytron,
        int? sttlsdathang = null,
        string? tenkhachhang = null,
        string? tenduan = null,
        string? bienso = null,
        string? tenmacbetong = null)
    {
        if (sttlsdathang.HasValue && !db.McLsdathangs.Any(d => d.STT == sttlsdathang.Value))
        {
            db.McLsdathangs.Add(new McLsdathang
            {
                STT = sttlsdathang.Value,
                TENKHACHHANG = tenkhachhang ?? "KH Test",
                TENDUAN = tenduan ?? "Dự án Test",
                DIADIEMXD = "TP HCM",
                TENHANGMUC = "Nền",
                METKHOIDATHANG = 100f,
                METKHOITICHLUY = 50f,
                TONGSOPHIEU = 5
            });
            await db.SaveChangesAsync();
        }

        db.McLstrons.Add(new McLstron
        {
            STTLSTRON = sttlstron,
            MATRAM = matram,
            MALSTRON = malstron,
            NGAYTRON = ngaytron,
            STTLSDATHANG = sttlsdathang,
            BIENSO = bienso ?? "51A-12345",
            TENMACBETONG = tenmacbetong ?? "M300",
            SOPHIEU = 1,
            TENLAIXE = "Nguyễn Văn A"
        });
        await db.SaveChangesAsync();

        // Always seed 1 default batch so the ticket produces a row (per-batch model)
        var machitiet = sttlstron * 1000 + 1;
        if (!db.McLschitietmetrons.Any(ct => ct.MACHITIETMETRON == machitiet))
        {
            db.McLschitietmetrons.Add(new McLschitietmetron
            {
                MACHITIETMETRON = machitiet,
                STTLSTRON = sttlstron,
                M3METRON = 2f,
                SOTTMETRON = 1
            });
            await db.SaveChangesAsync();
        }
    }

    /// <summary>
    /// Seed batch detail rows (McLschitietmetron) for a ticket to produce M3 values.
    /// Replaces the default batch created by SeedTicket.
    /// </summary>
    private static async Task SeedBatchDetails(
        AppDbContext db, int sttlstron, params float[] m3Values)
    {
        // Remove default batch if present
        var defaultBatch = db.McLschitietmetrons.FirstOrDefault(ct => ct.MACHITIETMETRON == sttlstron * 1000 + 1);
        if (defaultBatch != null)
        {
            db.McLschitietmetrons.Remove(defaultBatch);
            await db.SaveChangesAsync();
        }

        for (int i = 0; i < m3Values.Length; i++)
        {
            var machitiet = sttlstron * 1000 + i + 1;
            db.McLschitietmetrons.Add(new McLschitietmetron
            {
                MACHITIETMETRON = machitiet,
                STTLSTRON = sttlstron,
                M3METRON = m3Values[i],
                SOTTMETRON = i + 1
            });
        }
        await db.SaveChangesAsync();
    }

    /// <summary>
    /// Seed gate column definition in MC_CUAVL (master table) for a station.
    /// Also seeds MC_LSCUAVL (snapshot) so batch-level FK works.
    /// </summary>
    private static async Task SeedGate(AppDbContext db, int macuavl, int matram, string tencuavl)
    {
        if (!db.McCuavls.Any(c => c.MACUAVL == macuavl))
        {
            db.McCuavls.Add(new McCuavl
            {
                MACUAVL = macuavl,
                STTCUAVL = macuavl,
                MATRAM = matram,
                TENCUAVL = tencuavl
            });
        }
        if (!db.McLscuavls.Any(c => c.MACUAVL == macuavl))
        {
            db.McLscuavls.Add(new McLscuavl
            {
                MACUAVL = macuavl,
                MATRAM = matram,
                TENCUAVL = tencuavl
            });
        }
        await db.SaveChangesAsync();
    }

    /// <summary>
    /// Seed gate quantity at batch level (McLschitietmetronlscuavl).
    /// Auto-creates a batch (McLschitietmetron) if not already present.
    /// </summary>
    private static async Task SeedGateQuantity(
        AppDbContext db, int sttlstron, int macuavl, float soluong)
    {
        // Ensure a batch exists for this ticket
        var machitiet = sttlstron * 1000 + 1;
        if (!db.McLschitietmetrons.Any(ct => ct.MACHITIETMETRON == machitiet))
        {
            db.McLschitietmetrons.Add(new McLschitietmetron
            {
                MACHITIETMETRON = machitiet,
                STTLSTRON = sttlstron,
                M3METRON = 2f,
                SOTTMETRON = 1
            });
            await db.SaveChangesAsync();
        }

        db.McLschitietmetronlscuavls.Add(new McLschitietmetronlscuavl
        {
            MACHITIETMETRON = machitiet,
            MACUAVL = macuavl,
            SOLUONG = soluong,
            SOLUONGT = 0f,
            SOLUONGCP = soluong
        });
        await db.SaveChangesAsync();
    }

    /// <summary>
    /// Seed a station (McTramtron).
    /// </summary>
    private static async Task SeedStation(AppDbContext db, int matram, int machutram, string tentram)
    {
        db.McTramtrons.Add(new McTramtron
        {
            MATRAM = matram,
            MACHUTRAM = machutram,
            TENTRAM = tentram
        });
        await db.SaveChangesAsync();
    }

    /// <summary>
    /// Helper to call Index and extract the ThongKeIndexViewModel.
    /// </summary>
    private static async Task<ThongKeIndexViewModel> CallIndex(
        ThongKeController ctrl,
        DateTime? fromDate = null, DateTime? toDate = null,
        string? filterKH = null, string? filterXe = null,
        string? filterMacBT = null, string? filterDuAn = null,
        string? filterHM = null)
    {
        var result = await ctrl.Index(fromDate: fromDate, toDate: toDate, filterKH: filterKH, filterXe: filterXe, filterMacBT: filterMacBT, filterDuAn: filterDuAn, filterHM: filterHM);
        var view = result.Should().BeOfType<ViewResult>().Subject;
        return view.Model.Should().BeOfType<ThongKeIndexViewModel>().Subject;
    }

    // ══════════════════════════════════════════════════════════════════════
    //  Station Scoping (3 branches — K011)
    // ══════════════════════════════════════════════════════════════════════

    #region Station Scoping

    [Fact]
    public async Task Index_StationSelected_ReturnsOnlyStationTickets()
    {
        using var db = new TestDbFactory();
        var today = DateTime.Today;

        await SeedTicket(db.Context, 1, matram: 10, malstron: 1, ngaytron: today);
        await SeedTicket(db.Context, 2, matram: 20, malstron: 2, ngaytron: today);

        var tenant = CreateTenantMock(stationId: 10);
        var ctrl = CreateController(db.Context, tenant.Object);

        var model = await CallIndex(ctrl, today, today);

        model.Rows.Should().ContainSingle();
        model.Rows[0].STTLSTRON.Should().Be(1);
    }

    [Fact]
    public async Task Index_TenantAdmin_NoStation_ReturnsTenantTickets()
    {
        using var db = new TestDbFactory();
        var today = DateTime.Today;

        await SeedStation(db.Context, 10, machutram: 1, "Trạm 1");
        await SeedStation(db.Context, 20, machutram: 2, "Trạm 2");

        await SeedTicket(db.Context, 1, matram: 10, malstron: 1, ngaytron: today);
        await SeedTicket(db.Context, 2, matram: 20, malstron: 2, ngaytron: today);

        var tenant = CreateTenantMock(tenantId: 1, isTenantAdmin: true);
        var ctrl = CreateController(db.Context, tenant.Object);

        var model = await CallIndex(ctrl, today, today);

        model.Rows.Should().ContainSingle();
        model.Rows[0].STTLSTRON.Should().Be(1, "only station 10 belongs to tenant 1");
    }

    [Fact]
    public async Task Index_SuperAdmin_NoStation_ReturnsAllTickets()
    {
        using var db = new TestDbFactory();
        var today = DateTime.Today;

        await SeedTicket(db.Context, 1, matram: 10, malstron: 1, ngaytron: today);
        await SeedTicket(db.Context, 2, matram: 20, malstron: 2, ngaytron: today);
        await SeedTicket(db.Context, 3, matram: 30, malstron: 3, ngaytron: today);

        var tenant = CreateTenantMock(isSuperAdmin: true);
        var ctrl = CreateController(db.Context, tenant.Object);

        var model = await CallIndex(ctrl, today, today);

        model.Rows.Should().HaveCount(3);
    }

    #endregion

    // ══════════════════════════════════════════════════════════════════════
    //  Sentinel Exclusion
    // ══════════════════════════════════════════════════════════════════════

    #region Sentinel Exclusion

    [Fact]
    public async Task Index_ExcludesSentinelMALSTRON()
    {
        using var db = new TestDbFactory();
        var today = DateTime.Today;

        await SeedTicket(db.Context, 1, matram: 10, malstron: 42, ngaytron: today);
        await SeedTicket(db.Context, 2, matram: 10, malstron: 1000000000, ngaytron: today);

        var tenant = CreateTenantMock(stationId: 10);
        var ctrl = CreateController(db.Context, tenant.Object);

        var model = await CallIndex(ctrl, today, today);

        model.Rows.Should().ContainSingle();
        model.Rows[0].STTLSTRON.Should().Be(1, "sentinel MALSTRON=1000000000 excluded");
    }

    #endregion

    // ══════════════════════════════════════════════════════════════════════
    //  Date Range Filtering
    // ══════════════════════════════════════════════════════════════════════

    #region Date Range

    [Fact]
    public async Task Index_DateRange_FiltersCorrectly()
    {
        using var db = new TestDbFactory();
        var day1 = new DateTime(2026, 1, 1);
        var day2 = new DateTime(2026, 1, 2);
        var day3 = new DateTime(2026, 1, 3);

        await SeedTicket(db.Context, 1, matram: 10, malstron: 1, ngaytron: day1);
        await SeedTicket(db.Context, 2, matram: 10, malstron: 2, ngaytron: day2);
        await SeedTicket(db.Context, 3, matram: 10, malstron: 3, ngaytron: day3);

        var tenant = CreateTenantMock(stationId: 10);
        var ctrl = CreateController(db.Context, tenant.Object);

        // Range covers day1 and day2 only
        var model = await CallIndex(ctrl, day1, day2);

        model.Rows.Should().HaveCount(2);
        model.Rows.Select(r => r.STTLSTRON).Should().BeEquivalentTo(new int[] { 1, 2 });
    }

    [Fact]
    public async Task Index_DefaultDateRange_UsesToday()
    {
        using var db = new TestDbFactory();
        var today = DateTime.Today;

        await SeedTicket(db.Context, 1, matram: 10, malstron: 1, ngaytron: today);
        await SeedTicket(db.Context, 2, matram: 10, malstron: 2, ngaytron: today.AddDays(-1));

        var tenant = CreateTenantMock(stationId: 10);
        var ctrl = CreateController(db.Context, tenant.Object);

        // No date params → defaults to this_month (first of month to today)
        var model = await CallIndex(ctrl);

        var firstOfMonth = new DateTime(today.Year, today.Month, 1);
        model.FromDate.Should().Be(firstOfMonth);
        model.ToDate.Should().Be(today);
        model.Rows.Should().HaveCount(2); // both today and yesterday are in this month
    }

    #endregion

    // ══════════════════════════════════════════════════════════════════════
    //  Optional Text Filters
    // ══════════════════════════════════════════════════════════════════════

    #region Optional Text Filters

    [Fact]
    public async Task Index_FilterKhachHang_NarrowsResults()
    {
        using var db = new TestDbFactory();
        var today = DateTime.Today;

        await SeedTicket(db.Context, 1, matram: 10, malstron: 1, ngaytron: today,
            sttlsdathang: 100, tenkhachhang: "Công ty Alpha");
        await SeedTicket(db.Context, 2, matram: 10, malstron: 2, ngaytron: today,
            sttlsdathang: 200, tenkhachhang: "Công ty Beta");

        var tenant = CreateTenantMock(stationId: 10);
        var ctrl = CreateController(db.Context, tenant.Object);

        var model = await CallIndex(ctrl, today, today, filterKH: "Công ty Alpha");

        model.Rows.Should().ContainSingle();
        model.Rows[0].TENKHACHHANG.Should().Be("Công ty Alpha");
    }

    [Fact]
    public async Task Index_FilterBienSo_NarrowsResults()
    {
        using var db = new TestDbFactory();
        var today = DateTime.Today;

        await SeedTicket(db.Context, 1, matram: 10, malstron: 1, ngaytron: today, bienso: "51A-111");
        await SeedTicket(db.Context, 2, matram: 10, malstron: 2, ngaytron: today, bienso: "60B-222");

        var tenant = CreateTenantMock(stationId: 10);
        var ctrl = CreateController(db.Context, tenant.Object);

        var model = await CallIndex(ctrl, today, today, filterXe: "51A-111");

        model.Rows.Should().ContainSingle();
        model.Rows[0].BIENSO.Should().Be("51A-111");
    }

    [Fact]
    public async Task Index_FilterMacBeTong_NarrowsResults()
    {
        using var db = new TestDbFactory();
        var today = DateTime.Today;

        await SeedTicket(db.Context, 1, matram: 10, malstron: 1, ngaytron: today, tenmacbetong: "M300");
        await SeedTicket(db.Context, 2, matram: 10, malstron: 2, ngaytron: today, tenmacbetong: "M400");

        var tenant = CreateTenantMock(stationId: 10);
        var ctrl = CreateController(db.Context, tenant.Object);

        var model = await CallIndex(ctrl, today, today, filterMacBT: "M300");

        model.Rows.Should().ContainSingle();
        model.Rows[0].TENMACBETONG.Should().Be("M300");
    }

    [Fact]
    public async Task Index_FilterDuAn_NarrowsResults()
    {
        using var db = new TestDbFactory();
        var today = DateTime.Today;

        await SeedTicket(db.Context, 1, matram: 10, malstron: 1, ngaytron: today,
            sttlsdathang: 100, tenduan: "Cầu Thủ Thiêm");
        await SeedTicket(db.Context, 2, matram: 10, malstron: 2, ngaytron: today,
            sttlsdathang: 200, tenduan: "Metro Bến Thành");

        var tenant = CreateTenantMock(stationId: 10);
        var ctrl = CreateController(db.Context, tenant.Object);

        var model = await CallIndex(ctrl, today, today, filterDuAn: "Metro Bến Thành");

        model.Rows.Should().ContainSingle();
        model.Rows[0].TENDUAN.Should().Contain("Metro");
    }

    #endregion

    // ══════════════════════════════════════════════════════════════════════
    //  Gate Columns
    // ══════════════════════════════════════════════════════════════════════

    #region Gate Columns

    [Fact]
    public async Task Index_WithStation_ReturnsGateColumns()
    {
        using var db = new TestDbFactory();
        var today = DateTime.Today;

        await SeedGate(db.Context, 1, matram: 10, "Cửa 1");
        await SeedGate(db.Context, 2, matram: 10, "Cửa 2");
        await SeedTicket(db.Context, 1, matram: 10, malstron: 1, ngaytron: today);
        // Seed gate quantities so gate columns are derived from batch data
        await SeedGateQuantity(db.Context, 1, 1, 100f);
        await SeedGateQuantity(db.Context, 1, 2, 200f);

        var tenant = CreateTenantMock(stationId: 10);
        var ctrl = CreateController(db.Context, tenant.Object);

        var model = await CallIndex(ctrl, today, today);

        model.GateColumns.Should().HaveCount(2);
        model.GateColumns[0].Should().Be("Cửa 1");
        model.GateColumns[1].Should().Be("Cửa 2");
        model.HasStation.Should().BeTrue();
    }

    [Fact]
    public async Task Index_WithoutStation_NoGateColumns()
    {
        using var db = new TestDbFactory();
        var today = DateTime.Today;

        await SeedGate(db.Context, 1, matram: 10, "Cửa 1");
        await SeedTicket(db.Context, 1, matram: 10, malstron: 1, ngaytron: today);

        // SuperAdmin without station → no gate columns
        var tenant = CreateTenantMock(isSuperAdmin: true);
        var ctrl = CreateController(db.Context, tenant.Object);

        var model = await CallIndex(ctrl, today, today);

        model.GateColumns.Should().BeEmpty();
        model.HasStation.Should().BeFalse();
    }

    #endregion

    // ══════════════════════════════════════════════════════════════════════
    //  Footer Totals (m³ + Gate)
    // ══════════════════════════════════════════════════════════════════════

    #region Footer Totals

    [Fact]
    public async Task Index_TotalM3_SumsCorrectly()
    {
        using var db = new TestDbFactory();
        var today = DateTime.Today;

        await SeedTicket(db.Context, 1, matram: 10, malstron: 1, ngaytron: today);
        await SeedTicket(db.Context, 2, matram: 10, malstron: 2, ngaytron: today);

        // Ticket 1: batches with M3 = 2.5 + 3.0 = 5.5
        await SeedBatchDetails(db.Context, 1, 2.5f, 3.0f);
        // Ticket 2: batch with M3 = 4.0
        await SeedBatchDetails(db.Context, 2, 4.0f);

        var tenant = CreateTenantMock(stationId: 10);
        var ctrl = CreateController(db.Context, tenant.Object);

        var model = await CallIndex(ctrl, today, today);

        model.Rows.Should().HaveCount(3); // 2 batches from ticket 1 + 1 batch from ticket 2
        // Batch m³: 2.5 + 3.0 + 4.0 = 9.5
        model.TotalM3.Should().BeApproximately(9.5, 0.01);
    }

    [Fact]
    public async Task Index_GateTotals_SumCorrectly()
    {
        using var db = new TestDbFactory();
        var today = DateTime.Today;

        // Define gate columns for station 10
        await SeedGate(db.Context, 101, matram: 10, "Cát");
        await SeedGate(db.Context, 102, matram: 10, "Đá");

        // Two tickets at station 10
        await SeedTicket(db.Context, 1, matram: 10, malstron: 1, ngaytron: today);
        await SeedTicket(db.Context, 2, matram: 10, malstron: 2, ngaytron: today);

        // Ticket 1: gate quantities
        await SeedGateQuantity(db.Context, 1, 101, 100f);
        await SeedGateQuantity(db.Context, 1, 102, 200f);

        // Ticket 2: gate quantities
        await SeedGateQuantity(db.Context, 2, 101, 150f);
        await SeedGateQuantity(db.Context, 2, 102, 250f);

        var tenant = CreateTenantMock(stationId: 10);
        var ctrl = CreateController(db.Context, tenant.Object);

        var model = await CallIndex(ctrl, today, today);

        model.GateTotals.Should().ContainKey("Cát");
        model.GateTotals["Cát"].SOLUONG.Should().BeApproximately(250f, 0.01f);
        model.GateTotals.Should().ContainKey("Đá");
        model.GateTotals["Đá"].SOLUONG.Should().BeApproximately(450f, 0.01f);
    }

    #endregion

    // ══════════════════════════════════════════════════════════════════════
    //  ExportExcel Action
    // ══════════════════════════════════════════════════════════════════════

    #region ExportExcel

    private const string XlsxContentType =
        "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    [Fact]
    public async Task ExportExcel_ReturnsFileResult()
    {
        using var db = new TestDbFactory();
        var today = DateTime.Today;

        await SeedTicket(db.Context, 1, matram: 10, malstron: 1, ngaytron: today);
        await SeedBatchDetails(db.Context, 1, 5.0f);

        var tenant = CreateTenantMock(stationId: 10, stationName: "Trạm 1");
        var ctrl = CreateController(db.Context, tenant.Object);

        var result = await ctrl.ExportExcel(fromDate: today, toDate: today);

        var file = result.Should().BeOfType<FileContentResult>().Subject;
        file.ContentType.Should().Be(XlsxContentType);
        file.FileContents.Should().NotBeEmpty();

        // Verify the bytes are a valid xlsx
        using var wb = new XLWorkbook(new MemoryStream(file.FileContents));
        wb.Worksheets.Should().HaveCount(1);
    }

    [Fact]
    public async Task ExportExcel_FilenameContainsDateRange()
    {
        using var db = new TestDbFactory();
        var from = new DateTime(2026, 3, 1);
        var to = new DateTime(2026, 3, 15);

        await SeedTicket(db.Context, 1, matram: 10, malstron: 1, ngaytron: from);

        var tenant = CreateTenantMock(stationId: 10, stationName: "Trạm 1");
        var ctrl = CreateController(db.Context, tenant.Object);

        var result = await ctrl.ExportExcel(fromDate: from, toDate: to);

        var file = result.Should().BeOfType<FileContentResult>().Subject;
        file.FileDownloadName.Should().Be("thongke-20260301-20260315.xlsx");
    }

    [Fact]
    public async Task ExportExcel_StationScoping_OnlyMatchingStationData()
    {
        using var db = new TestDbFactory();
        var today = DateTime.Today;

        // Station 10 data
        await SeedTicket(db.Context, 1, matram: 10, malstron: 1, ngaytron: today,
            sttlsdathang: 100, tenkhachhang: "KH Trạm 10");
        await SeedBatchDetails(db.Context, 1, 3.0f);

        // Station 20 data — should be excluded
        await SeedTicket(db.Context, 2, matram: 20, malstron: 2, ngaytron: today,
            sttlsdathang: 200, tenkhachhang: "KH Trạm 20");
        await SeedBatchDetails(db.Context, 2, 7.0f);

        // Gate for station 10
        await SeedGate(db.Context, 50, matram: 10, "Cửa A");
        await SeedGateQuantity(db.Context, 1, 50, 120f);

        var tenant = CreateTenantMock(stationId: 10, stationName: "Trạm 10");
        var ctrl = CreateController(db.Context, tenant.Object);

        var result = await ctrl.ExportExcel(fromDate: today, toDate: today);
        var file = result.Should().BeOfType<FileContentResult>().Subject;

        using var wb = new XLWorkbook(new MemoryStream(file.FileContents));
        var ws = wb.Worksheet(1);

        // Only 1 data row (station 10), not 2
        ws.Cell(8, 5).GetString().Should().Be("KH Trạm 10");
        ws.Cell(9, 1).GetString().Should().Be("Tổng cộng",
            "row 9 should be totals, not a second data row");

        // Station header
        ws.Cell(3, 1).GetString().Should().Contain("Trạm 10");
    }

    [Fact]
    public async Task ExportExcel_DefaultDates_UsesToday()
    {
        using var db = new TestDbFactory();
        var today = DateTime.Today;

        await SeedTicket(db.Context, 1, matram: 10, malstron: 1, ngaytron: today);

        var tenant = CreateTenantMock(stationId: 10, stationName: "Trạm 1");
        var ctrl = CreateController(db.Context, tenant.Object);

        // null dates → defaults to this_month
        var result = await ctrl.ExportExcel(null, null, null, null, null, null, null);
        var file = result.Should().BeOfType<FileContentResult>().Subject;

        var firstOfMonth = new DateTime(today.Year, today.Month, 1);
        var expected = $"thongke-{firstOfMonth:yyyyMMdd}-{today:yyyyMMdd}.xlsx";
        file.FileDownloadName.Should().Be(expected);
    }

    #endregion

}
