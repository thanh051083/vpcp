using VPCP.Core.Constants;
using VPCP.Core.Interfaces;
using VPCP.Infrastructure.Authorization;
using VPCP.Infrastructure.Data;
using VPCP.Web.Models;
using VPCP.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
namespace VPCP.Web.Controllers;

[Authorize]
[HasPermission(PermissionCodes.ThongKeView)]
public class ThongKeController : Controller
{
    private readonly AppDbContext _context;
    private readonly ITenantContext _tenantContext;
    private readonly ThongKeExcelService _excelService;

    public ThongKeController(AppDbContext context, ITenantContext tenantContext, ThongKeExcelService excelService)
    {
        _context = context;
        _tenantContext = tenantContext;
        _excelService = excelService;
    }

    public async Task<IActionResult> Index(
        string? timeFilter = null,
        DateTime? fromDate = null, DateTime? toDate = null,
        string? filterKH = null, string? filterXe = null, string? filterMacBT = null, string? filterDuAn = null, string? filterHM = null,
        string? viewMode = "chi_tiet",
        bool groupKH = true, bool groupXe = true, bool groupMac = true, bool groupHM = true)
    {
        var (from, to, effectiveFilter) = VPCP.Web.Helpers.DateRangeHelper.Resolve(timeFilter, fromDate, toDate);
        var model = await BuildViewModel(from, to,
            filterKH, filterXe, filterMacBT, filterDuAn, filterHM,
            viewMode ?? "chi_tiet", groupKH, groupXe, groupMac, groupHM);
        model.TimeFilter = effectiveFilter;
        return View(model);
    }

    public async Task<IActionResult> ExportExcel(
        string? timeFilter = null,
        DateTime? fromDate = null, DateTime? toDate = null,
        string? filterKH = null, string? filterXe = null, string? filterMacBT = null, string? filterDuAn = null, string? filterHM = null,
        string? viewMode = "chi_tiet",
        bool groupKH = true, bool groupXe = true, bool groupMac = true, bool groupHM = true)
    {
        var (from, to, _) = VPCP.Web.Helpers.DateRangeHelper.Resolve(timeFilter, fromDate, toDate);

        var model = await BuildViewModel(from, to, filterKH, filterXe, filterMacBT, filterDuAn, filterHM,
            viewMode ?? "chi_tiet", groupKH, groupXe, groupMac, groupHM);
        var bytes = _excelService.Generate(model);
        var filename = $"thongke-{from:yyyyMMdd}-{to:yyyyMMdd}.xlsx";

        return File(bytes,
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            filename);
    }

    private async Task<ThongKeIndexViewModel> BuildViewModel(
        DateTime from, DateTime to,
        string? filterKH, string? filterXe, string? filterMacBT, string? filterDuAn, string? filterHM,
        string viewMode = "chi_tiet",
        bool groupKH = true, bool groupXe = true, bool groupMac = true, bool groupHM = true)
    {
        var nextDay = to.AddDays(1);

        // Base query: tickets in date range, excluding sentinel MALSTRON
        var query = _context.McLstrons
            .AsNoTracking()
            .Where(l => l.MALSTRON != 1000000000
                && l.NGAYTRON.HasValue
                && l.NGAYTRON.Value >= from
                && l.NGAYTRON.Value < nextDay);

        // Station scoping (3 branches — K011)
        int? stationId = _tenantContext.StationId;
        if (stationId.HasValue)
        {
            query = query.Where(l => l.MATRAM == stationId.Value);
        }
        else if (_tenantContext.IsTenantAdmin)
        {
            var tenantId = _tenantContext.TenantId;
            var stationIds = await _context.McTramtrons
                .AsNoTracking()
                .Where(t => t.MACHUTRAM == tenantId)
                .Select(t => t.MATRAM)
                .ToListAsync();

            query = query.Where(l => stationIds.Contains(l.MATRAM));
        }

        // Materialize with eager loads (batch detail + gate + loaivl for phụ gia names)
        var items = await query
            .Include(l => l.Lsdathang)
            .Include(l => l.LschitietmetronList)
                .ThenInclude(ct => ct.LschitietmetronlscuavlList)
                    .ThenInclude(cv => cv.Lscuavl)
                        .ThenInclude(c => c!.Lsloaivl)
            .OrderBy(l => l.NGAYTRON)
            .ThenBy(l => l.STTLSTRON)
            .ToListAsync();

        // ── Derive gate columns from first batch's snapshot data ──
        // (MC_LSCUAVL names, ordered by MACUAVL — matches actual data structure)
        var gateColumns = new List<string>();
        var gateLoaivlMap = new Dictionary<string, string>(); // gate name → LOAIVL type
        var firstBatch = items
            .SelectMany(l => l.LschitietmetronList)
            .FirstOrDefault();
        if (firstBatch != null)
        {
            var orderedGates = firstBatch.LschitietmetronlscuavlList
                .Where(cv => cv.Lscuavl != null)
                .OrderBy(cv => cv.MACUAVL)
                .ToList();
            foreach (var cv in orderedGates)
            {
                var name = cv.Lscuavl!.TENCUAVL ?? "";
                // Handle duplicate names by appending suffix
                var uniqueName = name;
                var suffix = 2;
                while (gateColumns.Contains(uniqueName))
                {
                    uniqueName = $"{name} {suffix}";
                    suffix++;
                }
                gateColumns.Add(uniqueName);
                if (cv.Lscuavl.Lsloaivl != null)
                    gateLoaivlMap.TryAdd(uniqueName, cv.Lscuavl.Lsloaivl.TENLOAIVL ?? "");
            }
        }

        // ── Build per-batch rows (each batch = 1 row, as per legacy code) ──
        var allRows = new List<ThongKeRowViewModel>();
        foreach (var ticket in items)
        {
            foreach (var batch in ticket.LschitietmetronList.OrderBy(ct => ct.SOTTMETRON))
            {
                // Per-batch gate quantities by ordinal position
                var batchGateRecords = batch.LschitietmetronlscuavlList
                    .OrderBy(cv => cv.MACUAVL)
                    .ToList();

                var gateQty = new Dictionary<string, ThongKeGateQuantity>();
                for (var i = 0; i < batchGateRecords.Count && i < gateColumns.Count; i++)
                {
                    var cv = batchGateRecords[i];
                    gateQty[gateColumns[i]] = new ThongKeGateQuantity
                    {
                        SOLUONG = cv.SOLUONG ?? 0,
                        SOLUONGT = cv.SOLUONGT ?? 0
                    };
                }

                // Phụ gia names from batch-level records
                var phuGiaNames = batchGateRecords
                    .Where(cv => cv.Lscuavl?.Lsloaivl?.COPHAIPHUGIA == true)
                    .Select(cv => cv.Lscuavl!.TENCUAVL ?? "")
                    .Where(n => !string.IsNullOrEmpty(n))
                    .ToList();

                allRows.Add(new ThongKeRowViewModel
                {
                    STTLSTRON = ticket.STTLSTRON,
                    SOPHIEU = ticket.SOPHIEU,
                    NGAYTRON = ticket.NGAYTRON,
                    GIOBATDAU = ticket.GIOBATDAU,
                    GIOXONG = ticket.GIOXONG,
                    TENKHACHHANG = ticket.Lsdathang?.TENKHACHHANG,
                    TENDUAN = ticket.Lsdathang?.TENDUAN,
                    TENHANGMUC = ticket.Lsdathang?.TENHANGMUC,
                    DIADIEMXD = ticket.Lsdathang?.DIADIEMXD,
                    BIENSO = ticket.BIENSO,
                    TENMACBETONG = ticket.TENMACBETONG,
                    M3METRON = (double)(batch.M3METRON ?? 0f),
                    TenPhuGia = phuGiaNames.Any() ? string.Join(", ", phuGiaNames) : null,
                    GateQuantities = gateQty
                });
            }
        }

        // ── Apply filters (client-side, matching legacy exact-match behavior) ──
        var filteredRows = allRows.AsEnumerable();
        if (!string.IsNullOrWhiteSpace(filterKH) && filterKH != "Tất cả")
            filteredRows = filteredRows.Where(r => string.Equals(r.TENKHACHHANG, filterKH.Trim(), StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(filterXe) && filterXe != "Tất cả")
            filteredRows = filteredRows.Where(r => string.Equals(r.BIENSO, filterXe.Trim(), StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(filterMacBT) && filterMacBT != "Tất cả")
            filteredRows = filteredRows.Where(r => string.Equals(r.TENMACBETONG, filterMacBT.Trim(), StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(filterDuAn) && filterDuAn != "Tất cả")
            filteredRows = filteredRows.Where(r => string.Equals(r.TENDUAN, filterDuAn.Trim(), StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(filterHM) && filterHM != "Tất cả")
            filteredRows = filteredRows.Where(r => string.Equals(r.TENHANGMUC, filterHM.Trim(), StringComparison.OrdinalIgnoreCase));

        var rows = filteredRows.ToList();

        // ── Tổng hợp mode: group by selected dimensions and SUM quantities ──
        if (viewMode == "tong_hop")
        {
            rows = rows
                .GroupBy(r => new
                {
                    KH = groupKH ? r.TENKHACHHANG : null,
                    Xe = groupXe ? r.BIENSO : null,
                    Mac = groupMac ? r.TENMACBETONG : null,
                    HM = groupHM ? r.TENDUAN : null
                })
                .Select(g =>
                {
                    var first = g.First();
                    var sumGateQty = new Dictionary<string, ThongKeGateQuantity>();
                    foreach (var gateName in gateColumns)
                    {
                        sumGateQty[gateName] = new ThongKeGateQuantity
                        {
                            SOLUONG = (float)g.Sum(r =>
                                r.GateQuantities.TryGetValue(gateName, out var q) ? q.SOLUONG : 0),
                            SOLUONGT = (float)g.Sum(r =>
                                r.GateQuantities.TryGetValue(gateName, out var q) ? q.SOLUONGT : 0)
                        };
                    }
                    return new ThongKeRowViewModel
                    {
                        STTLSTRON = first.STTLSTRON,
                        SOPHIEU = first.SOPHIEU,
                        NGAYTRON = first.NGAYTRON,
                        GIOBATDAU = first.GIOBATDAU,
                        GIOXONG = first.GIOXONG,
                        TENKHACHHANG = groupKH ? first.TENKHACHHANG : null,
                        TENDUAN = groupHM ? first.TENDUAN : null,
                        TENHANGMUC = first.TENHANGMUC,
                        DIADIEMXD = first.DIADIEMXD,
                        BIENSO = groupXe ? first.BIENSO : null,
                        TENMACBETONG = groupMac ? first.TENMACBETONG : null,
                        M3METRON = g.Sum(r => r.M3METRON),
                        TenPhuGia = first.TenPhuGia,
                        GateQuantities = sumGateQty
                    };
                })
                .ToList();
        }

        // ── Footer totals ──
        var totalM3 = rows.Sum(r => r.M3METRON);
        var gateTotals = new Dictionary<string, ThongKeGateQuantity>();
        foreach (var gateName in gateColumns)
        {
            gateTotals[gateName] = new ThongKeGateQuantity
            {
                SOLUONG = (float)rows.Sum(r =>
                    r.GateQuantities.TryGetValue(gateName, out var q) ? q.SOLUONG : 0),
                SOLUONGT = (float)rows.Sum(r =>
                    r.GateQuantities.TryGetValue(gateName, out var q) ? q.SOLUONGT : 0)
            };
        }
        var totalKg = gateTotals.Values.Sum(g => (double)g.SOLUONG);

        // ── Material summary (Thống kê tổng): columns = LOAIVL type, rows = gate index ──
        var loaivlOrder = new[] { "CAT", "DA", "XIMANG", "NUOC", "PHUGIA" };
        var loaivlDisplay = new Dictionary<string, string>
        {
            ["CAT"] = "CÁT", ["DA"] = "ĐÁ", ["XIMANG"] = "XI MĂNG",
            ["NUOC"] = "NƯỚC", ["PHUGIA"] = "PHU GIA"
        };

        var materialSummary = loaivlOrder
            .Select(loai => new ThongKeMaterialSummary
            {
                DisplayName = loaivlDisplay.GetValueOrDefault(loai, loai),
                DonViTinh = loai == "NUOC" ? "LÍT" : "KG",
                GateValues = gateColumns
                    .Where(g => gateLoaivlMap.GetValueOrDefault(g) == loai)
                    .Select(g => gateTotals.TryGetValue(g, out var q) ? q.SOLUONG : 0)
                    .ToList()
            })
            .Where(ms => ms.GateValues.Any())
            .ToList();

        // ── Dropdown options (from all rows before filter) ──
        var khOptions = allRows.Select(r => r.TENKHACHHANG).Where(x => !string.IsNullOrEmpty(x)).Distinct().OrderBy(x => x).ToList()!;
        var duAnOptions = allRows.Select(r => r.TENDUAN).Where(x => !string.IsNullOrEmpty(x)).Distinct().OrderBy(x => x).ToList()!;
        var macOptions = allRows.Select(r => r.TENMACBETONG).Where(x => !string.IsNullOrEmpty(x)).Distinct().OrderBy(x => x).ToList()!;
        var xeOptions = allRows.Select(r => r.BIENSO).Where(x => !string.IsNullOrEmpty(x)).Distinct().OrderBy(x => x).ToList()!;
        var hmOptions = allRows.Select(r => r.TENHANGMUC).Where(x => !string.IsNullOrEmpty(x)).Distinct().OrderBy(x => x).ToList()!;

        return new ThongKeIndexViewModel
        {
            FromDate = from,
            ToDate = to,
            FilterKhachHang = filterKH,
            FilterBienSo = filterXe,
            FilterMacBeTong = filterMacBT,
            FilterDuAn = filterDuAn,
            FilterHangMuc = filterHM,
            ViewMode = viewMode,
            GroupKH = groupKH,
            GroupXe = groupXe,
            GroupMac = groupMac,
            GroupHM = groupHM,
            Rows = rows,
            GateColumns = gateColumns,
            TotalM3 = totalM3,
            TotalKg = totalKg,
            GateTotals = gateTotals,
            MaterialSummary = materialSummary,
            KhachHangOptions = khOptions!,
            DuAnOptions = duAnOptions!,
            MacBeTongOptions = macOptions!,
            XeOptions = xeOptions!,
            HangMucOptions = hmOptions!,
            HasStation = stationId.HasValue,
            StationName = _tenantContext.StationName
        };
    }

}
