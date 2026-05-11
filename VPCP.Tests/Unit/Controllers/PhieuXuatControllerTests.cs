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
/// Tests for PhieuXuatController: station scoping (3 branches),
/// sentinel exclusion, date filtering, Details eager loading.
/// ExportPdf tests removed — PDF export replaced by ExportDocx (TPL-04/TPL-05).
/// ExportDocx tests are in ExportDocxTests.cs.
/// </summary>
public class PhieuXuatControllerTests
{
    // ── Shared helpers ──

    private static Mock<ITenantContext> CreateTenantMock(
        int tenantId = 1, bool isSuperAdmin = false, bool isTenantAdmin = false, int? stationId = null, string? stationName = null)
    {
        var tenant = new Mock<ITenantContext>();
        tenant.Setup(t => t.TenantId).Returns(tenantId);
        tenant.Setup(t => t.IsSuperAdmin).Returns(isSuperAdmin);
        tenant.Setup(t => t.IsTenantAdmin).Returns(isTenantAdmin);
        tenant.Setup(t => t.StationId).Returns(stationId);
        tenant.Setup(t => t.StationName).Returns(stationName);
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
    /// Seed a minimal McLstron ticket with optional related entities.
    /// Returns the seeded McLstron's STTLSTRON.
    /// </summary>
    private static async Task<int> SeedTicket(
        AppDbContext db,
        int sttlstron,
        int matram,
        int malstron,
        DateTime ngaytron,
        int? sttlsdathang = null,
        string? tenkhachhang = null,
        string? bienso = null,
        string? tenmacbetong = null)
    {
        // Seed Lsdathang if FK provided
        if (sttlsdathang.HasValue && !db.McLsdathangs.Any(d => d.STT == sttlsdathang.Value))
        {
            db.McLsdathangs.Add(new McLsdathang
            {
                STT = sttlsdathang.Value,
                TENKHACHHANG = tenkhachhang ?? "KH Test",
                TENDUAN = "Dự án Test",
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

        return sttlstron;
    }

    /// <summary>
    /// Seed batch detail rows (McLschitietmetron + McLschitietmetronlscuavl)
    /// and gate totals (McLstronlscuavl + McLscuavl) for a ticket.
    /// </summary>
    private static async Task SeedTicketDetails(
        AppDbContext db,
        int sttlstron,
        int batchCount = 2,
        int gateCount = 2,
        int matram = 10)
    {
        // Seed gates (McLscuavl) — MATRAM must match the ticket's station
        for (int g = 1; g <= gateCount; g++)
        {
            var macuavl = (sttlstron * 100 + g); // unique per ticket
            if (!db.McLscuavls.Any(c => c.MACUAVL == macuavl))
            {
                db.McLscuavls.Add(new McLscuavl
                {
                    MACUAVL = macuavl,
                    MATRAM = matram,
                    TENCUAVL = $"Cửa {g}"
                });
            }
        }
        await db.SaveChangesAsync();

        // Seed gate totals (McLstronlscuavl)
        for (int g = 1; g <= gateCount; g++)
        {
            var macuavl = (sttlstron * 100 + g);
            db.McLstronlscuavls.Add(new McLstronlscuavl
            {
                STTLSTRON = sttlstron,
                MACUAVL = macuavl,
                SOLUONGTHUCTE = 100f + g,
                SOLUONGDM = 90f + g
            });
        }
        await db.SaveChangesAsync();

        // Seed batches (McLschitietmetron)
        for (int b = 1; b <= batchCount; b++)
        {
            var machitiet = sttlstron * 1000 + b; // unique per ticket
            db.McLschitietmetrons.Add(new McLschitietmetron
            {
                MACHITIETMETRON = machitiet,
                STTLSTRON = sttlstron,
                M3METRON = 2.5f,
                SOTTMETRON = b
            });
            await db.SaveChangesAsync();

            // Seed per-batch gate quantities (McLschitietmetronlscuavl)
            for (int g = 1; g <= gateCount; g++)
            {
                var macuavl = (sttlstron * 100 + g);
                db.McLschitietmetronlscuavls.Add(new McLschitietmetronlscuavl
                {
                    MACHITIETMETRON = machitiet,
                    MACUAVL = macuavl,
                    SOLUONG = 50f + g,
                    SOLUONGT = 48f + g,
                    SOLUONGCP = 45f + g
                });
            }
            await db.SaveChangesAsync();
        }
    }

    // ══════════════════════════════════════════════════════════════════════
    //  Index — Station Scoping
    // ══════════════════════════════════════════════════════════════════════

    #region Index — Station Scoping

    [Fact]
    public async Task Index_WithStationSelected_FiltersToStation()
    {
        using var db = new TestDbFactory();
        var today = DateTime.Today;

        await SeedTicket(db.Context, 1, matram: 10, malstron: 1, ngaytron: today);
        await SeedTicket(db.Context, 2, matram: 20, malstron: 2, ngaytron: today);

        var tenant = CreateTenantMock(stationId: 10);
        var ctrl = CreateController(db.Context, tenant.Object);

        var result = await ctrl.Index(date: today);

        var view = result.Should().BeOfType<ViewResult>().Subject;
        var model = view.Model.Should().BeOfType<PhieuXuatIndexViewModel>().Subject;
        model.Items.Should().ContainSingle();
        model.Items[0].STTLSTRON.Should().Be(1);
    }

    [Fact]
    public async Task Index_TenantAdmin_NoStation_FiltersToTenantStations()
    {
        using var db = new TestDbFactory();
        var today = DateTime.Today;

        // Station 10 belongs to tenant 1, station 20 belongs to tenant 2
        db.Context.McTramtrons.AddRange(
            new McTramtron { MATRAM = 10, TENTRAM = "Trạm 1", MACHUTRAM = 1 },
            new McTramtron { MATRAM = 20, TENTRAM = "Trạm 2", MACHUTRAM = 2 });
        await db.Context.SaveChangesAsync();

        await SeedTicket(db.Context, 1, matram: 10, malstron: 1, ngaytron: today);
        await SeedTicket(db.Context, 2, matram: 20, malstron: 2, ngaytron: today);

        var tenant = CreateTenantMock(tenantId: 1, isTenantAdmin: true);
        var ctrl = CreateController(db.Context, tenant.Object);

        var result = await ctrl.Index(date: today);

        var view = result.Should().BeOfType<ViewResult>().Subject;
        var model = view.Model.Should().BeOfType<PhieuXuatIndexViewModel>().Subject;
        model.Items.Should().ContainSingle();
        model.Items[0].STTLSTRON.Should().Be(1);
    }

    [Fact]
    public async Task Index_SuperAdmin_NoStation_ReturnsAllStations()
    {
        using var db = new TestDbFactory();
        var today = DateTime.Today;

        await SeedTicket(db.Context, 1, matram: 10, malstron: 1, ngaytron: today);
        await SeedTicket(db.Context, 2, matram: 20, malstron: 2, ngaytron: today);
        await SeedTicket(db.Context, 3, matram: 30, malstron: 3, ngaytron: today);

        // SuperAdmin: StationId=null, IsTenantAdmin=false, IsSuperAdmin=true
        var tenant = CreateTenantMock(isSuperAdmin: true);
        var ctrl = CreateController(db.Context, tenant.Object);

        var result = await ctrl.Index(date: today);

        var view = result.Should().BeOfType<ViewResult>().Subject;
        var model = view.Model.Should().BeOfType<PhieuXuatIndexViewModel>().Subject;
        model.Items.Should().HaveCount(3);
    }

    #endregion

    // ══════════════════════════════════════════════════════════════════════
    //  Index — Sentinel & Date Filtering
    // ══════════════════════════════════════════════════════════════════════

    #region Index — Sentinel & Date Filtering

    [Fact]
    public async Task Index_ExcludesSentinel()
    {
        using var db = new TestDbFactory();
        var today = DateTime.Today;

        await SeedTicket(db.Context, 1, matram: 10, malstron: 42, ngaytron: today);
        await SeedTicket(db.Context, 2, matram: 10, malstron: 1000000000, ngaytron: today); // sentinel

        var tenant = CreateTenantMock(stationId: 10);
        var ctrl = CreateController(db.Context, tenant.Object);

        var result = await ctrl.Index(date: today);

        var view = result.Should().BeOfType<ViewResult>().Subject;
        var model = view.Model.Should().BeOfType<PhieuXuatIndexViewModel>().Subject;
        model.Items.Should().ContainSingle();
        model.Items[0].STTLSTRON.Should().Be(1, "only the non-sentinel ticket should be returned");
    }

    [Fact]
    public async Task Index_FiltersByDate()
    {
        using var db = new TestDbFactory();
        var today = DateTime.Today;
        var yesterday = today.AddDays(-1);

        await SeedTicket(db.Context, 1, matram: 10, malstron: 1, ngaytron: today);
        await SeedTicket(db.Context, 2, matram: 10, malstron: 2, ngaytron: yesterday);

        var tenant = CreateTenantMock(stationId: 10);
        var ctrl = CreateController(db.Context, tenant.Object);

        var result = await ctrl.Index(date: today);

        var view = result.Should().BeOfType<ViewResult>().Subject;
        var model = view.Model.Should().BeOfType<PhieuXuatIndexViewModel>().Subject;
        model.Items.Should().ContainSingle();
        model.Items[0].STTLSTRON.Should().Be(1);
    }

    [Fact]
    public async Task Index_DefaultsToToday()
    {
        using var db = new TestDbFactory();
        var today = DateTime.Today;

        await SeedTicket(db.Context, 1, matram: 10, malstron: 1, ngaytron: today);

        var tenant = CreateTenantMock(stationId: 10);
        var ctrl = CreateController(db.Context, tenant.Object);

        var result = await ctrl.Index(); // no params → this_month

        var view = result.Should().BeOfType<ViewResult>().Subject;
        var model = view.Model.Should().BeOfType<PhieuXuatIndexViewModel>().Subject;
        var firstOfMonth = new DateTime(today.Year, today.Month, 1);
        model.FromDate.Should().Be(firstOfMonth);
        model.ToDate.Should().Be(today);
        model.Items.Should().ContainSingle();
    }

    #endregion

    // ══════════════════════════════════════════════════════════════════════
    //  Details
    // ══════════════════════════════════════════════════════════════════════

    #region Details

    [Fact]
    public async Task Details_ReturnsTicketWithFullData()
    {
        using var db = new TestDbFactory();
        var today = DateTime.Today;

        db.Context.McTramtrons.Add(new McTramtron { MATRAM = 10, TENTRAM = "Trạm 1", MACHUTRAM = 1, INPHIEUCP = true });
        await db.Context.SaveChangesAsync();

        await SeedTicket(db.Context, 100, matram: 10, malstron: 1, ngaytron: today,
            sttlsdathang: 500, tenkhachhang: "CTCP ABC");
        await SeedTicketDetails(db.Context, sttlstron: 100, batchCount: 2, gateCount: 2);

        var tenant = CreateTenantMock(stationId: 10);
        var ctrl = CreateController(db.Context, tenant.Object);

        var result = await ctrl.Details(100);

        var view = result.Should().BeOfType<ViewResult>().Subject;
        var vm = view.Model.Should().BeOfType<PhieuXuatDetailsViewModel>().Subject;

        // Ticket fields
        vm.STTLSTRON.Should().Be(100);
        vm.TENMACBETONG.Should().Be("M300");
        vm.BIENSO.Should().Be("51A-12345");

        // Lsdathang fields
        vm.TENKHACHHANG.Should().Be("CTCP ABC");
        vm.TENDUAN.Should().Be("Dự án Test");
        vm.METKHOIDATHANG.Should().Be(100f);

        // Gate totals
        vm.GateTotals.Should().HaveCount(2);
        vm.GateTotals[0].TENCUAVL.Should().Be("Cửa 1");
        vm.GateTotals[0].SOLUONGTHUCTE.Should().Be(101f); // from MC_LSTRONLSCUAVL (100f + gate 1)

        // Batches
        vm.Batches.Should().HaveCount(2);
        vm.Batches[0].SOTTMETRON.Should().Be(1);
        vm.Batches[0].M3METRON.Should().Be(2.5f);
        vm.Batches[0].GateQuantities.Should().HaveCount(2);

        // Per-batch gate quantity spot check (keyed by ordinal index)
        vm.Batches[0].GateQuantities.Should().ContainKey(0);
        vm.Batches[0].GateQuantities[0].SOLUONG.Should().Be(51f);
    }

    [Fact]
    public async Task Details_OutOfScope_RedirectsToIndex()
    {
        using var db = new TestDbFactory();
        var today = DateTime.Today;

        // Ticket belongs to station 20
        await SeedTicket(db.Context, 1, matram: 20, malstron: 1, ngaytron: today);

        // User has station 10 selected
        var tenant = CreateTenantMock(stationId: 10);
        var ctrl = CreateController(db.Context, tenant.Object);

        var result = await ctrl.Details(1);

        var redirect = result.Should().BeOfType<RedirectToActionResult>().Subject;
        redirect.ActionName.Should().Be("Index");
    }

    [Fact]
    public async Task Details_NonExistent_ReturnsNotFound()
    {
        using var db = new TestDbFactory();

        var tenant = CreateTenantMock(stationId: 10);
        var ctrl = CreateController(db.Context, tenant.Object);

        var result = await ctrl.Details(99999);

        result.Should().BeOfType<NotFoundResult>();
    }

    [Fact]
    public async Task Details_TenantAdmin_OutOfScope_RedirectsToIndex()
    {
        using var db = new TestDbFactory();
        var today = DateTime.Today;

        // Station 20 belongs to tenant 2
        db.Context.McTramtrons.Add(new McTramtron { MATRAM = 20, TENTRAM = "T2", MACHUTRAM = 2 });
        await db.Context.SaveChangesAsync();

        // Ticket at station 20
        await SeedTicket(db.Context, 1, matram: 20, malstron: 1, ngaytron: today);

        // User is TenantAdmin for tenant 1 (no station selected)
        var tenant = CreateTenantMock(tenantId: 1, isTenantAdmin: true);
        var ctrl = CreateController(db.Context, tenant.Object);

        var result = await ctrl.Details(1);

        var redirect = result.Should().BeOfType<RedirectToActionResult>().Subject;
        redirect.ActionName.Should().Be("Index");
    }

    #endregion
}
