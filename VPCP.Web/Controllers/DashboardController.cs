using VPCP.Core.Constants;
using VPCP.Core.Interfaces;
using VPCP.Infrastructure.Authorization;
using VPCP.Infrastructure.Data;
using VPCP.Web.Models;
using VPCP.Web.Resources;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Localization;
using System.Text.Json;

namespace VPCP.Web.Controllers;

[Authorize]
[HasPermission(PermissionCodes.DashboardBusinessView)]
public class DashboardController : Controller
{
    private readonly AppDbContext _context;
    private readonly ITenantContext _tenantContext;

    /// <summary>
    /// Cache key prefix for station STATUS snapshots.
    /// The original WinForms app stored STATUS snapshots in memory (trangthaistatusint)
    /// and compared on each timer tick. In the web app, we use IMemoryCache to approximate
    /// the same behavior across requests.
    /// </summary>
    private const string StatusSnapshotCacheKey = "StationStatusSnapshot";

    private readonly IMemoryCache _cache;
    private readonly IStringLocalizer<SharedResources> _localizer;

    public DashboardController(
        AppDbContext context,
        ITenantContext tenantContext,
        IMemoryCache cache,
        IStringLocalizer<SharedResources> localizer)
    {
        _context = context;
        _tenantContext = tenantContext;
        _cache = cache;
        _localizer = localizer;
    }

    public async Task<IActionResult> Index(string? chartTimeFilter = null, DateTime? chartFromDate = null, DateTime? chartToDate = null)
    {
        // ── Resolve time filter once — applies to ALL page data ──
        var today = DateTime.Today;
        var effectiveFilter = chartTimeFilter ?? "this_month";
        DateTime from;
        DateTime to;
        switch (effectiveFilter)
        {
            case "today":
                from = today; to = today; break;
            case "yesterday":
                from = today.AddDays(-1); to = today.AddDays(-1); break;
            case "this_week":
                from = today.AddDays(-(int)(today.DayOfWeek == DayOfWeek.Sunday ? 6 : today.DayOfWeek - DayOfWeek.Monday));
                to = today; break;
            case "last_week":
            {
                var thisMon = today.AddDays(-(int)(today.DayOfWeek == DayOfWeek.Sunday ? 6 : today.DayOfWeek - DayOfWeek.Monday));
                from = thisMon.AddDays(-7); to = thisMon.AddDays(-1); break;
            }
            case "last_month":
            {
                var firstThis = new DateTime(today.Year, today.Month, 1);
                to = firstThis.AddDays(-1); from = new DateTime(to.Year, to.Month, 1); break;
            }
            case "custom":
                from = chartFromDate ?? today; to = chartToDate ?? today;
                effectiveFilter = "custom"; break;
            default:
                effectiveFilter = "this_month";
                from = new DateTime(today.Year, today.Month, 1); to = today; break;
        }
        var nextDay = to.AddDays(1);

        var periodLabel = effectiveFilter switch
        {
            "today"      => _localizer["Dashboard_Period_Today"].Value,
            "yesterday"  => _localizer["Dashboard_Period_Yesterday"].Value,
            "this_week"  => _localizer["Dashboard_Period_ThisWeek"].Value,
            "last_week"  => _localizer["Dashboard_Period_LastWeek"].Value,
            "this_month" => _localizer["Dashboard_Period_ThisMonth"].Value,
            "last_month" => _localizer["Dashboard_Period_LastMonth"].Value,
            "custom"     => $"{from:dd/MM/yyyy} – {to:dd/MM/yyyy}",
            _            => _localizer["Dashboard_Period_ThisMonth"].Value
        };

        // ── Base query: period batches, excluding sentinel MALSTRON ──
        var query = _context.McLstrons
            .AsNoTracking()
            .Where(l => l.MALSTRON != 1000000000
                && l.NGAYTRON.HasValue
                && l.NGAYTRON.Value >= from
                && l.NGAYTRON.Value < nextDay);

        // Determine station IDs in scope (for batch filtering AND station overview)
        List<int>? scopedStationIds = null;

        if (_tenantContext.IsSuperAdmin)
        {
            scopedStationIds = await _context.McTramtrons
                .AsNoTracking()
                .Select(t => t.MATRAM)
                .ToListAsync();
        }
        else if (_tenantContext.TenantId.HasValue)
        {
            var tenantId = _tenantContext.TenantId;
            scopedStationIds = await _context.McTramtrons
                .AsNoTracking()
                .Where(t => t.MACHUTRAM == tenantId)
                .Select(t => t.MATRAM)
                .ToListAsync();
        }

        // Apply batch filter based on station selection
        if (_tenantContext.StationId.HasValue)
        {
            var stationId = _tenantContext.StationId.Value;
            query = query.Where(l => l.MATRAM == stationId);
        }
        else if (scopedStationIds != null)
        {
            query = query.Where(l => scopedStationIds.Contains(l.MATRAM));
        }

        // Total tickets
        var totalTickets = await query.CountAsync();

        // Total m³ and total batches
        var batchStats = await query
            .SelectMany(l => l.LschitietmetronList)
            .GroupBy(_ => 1)
            .Select(g => new
            {
                TotalM3 = g.Sum(d => (double?)(d.M3METRON ?? 0f)) ?? 0,
                TotalBatches = g.Select(d => d.STTLSTRON).Distinct().Count()
            })
            .OrderBy(_ => 1)
            .FirstOrDefaultAsync();

        // Recent 20 batches (within selected period)
        var recentBatches = await query
            .OrderByDescending(l => l.NGAYTRON)
            .ThenByDescending(l => l.STTLSTRON)
            .Take(20)
            .Include(l => l.Lsdathang)
            .Include(l => l.LschitietmetronList)
            .Select(l => new RecentBatchViewModel
            {
                Time = l.GIOBATDAU,
                Vehicle = l.BIENSO,
                Customer = l.Lsdathang != null ? l.Lsdathang.TENKHACHHANG : null,
                Grade = l.TENMACBETONG,
                M3 = l.LschitietmetronList.Sum(d => (double?)(d.M3METRON ?? 0f)) ?? 0
            })
            .ToListAsync();

        var model = new BusinessDashboardViewModel
        {
            TotalM3 = batchStats?.TotalM3 ?? 0,
            TotalBatches = batchStats?.TotalBatches ?? 0,
            TotalTickets = totalTickets,
            RecentBatches = recentBatches,
            StationName = _tenantContext.StationName,
            SelectedDate = from,
            HasStation = _tenantContext.StationId.HasValue,
            PeriodLabel = periodLabel,
            ChartTimeFilter = effectiveFilter,
            ChartFromDate = from,
            ChartToDate = to
        };

        // Station overview — uses same period for TotalM3 per station.
        // Connection status (IsActive) uses STATUS_UPDATED_AT (real-time, unaffected by filter).
        if (scopedStationIds != null && scopedStationIds.Count > 0)
        {
            model.ShowStationOverview = true;
            model.StationStatuses = await BuildStationStatusesAsync(from, nextDay, scopedStationIds);
        }

        await BuildChartData(model, from, to);

        return View(model);
    }

    private async Task BuildChartData(BusinessDashboardViewModel model, DateTime from, DateTime to)
    {
        var nextDay = to.AddDays(1);

        // Base query with sentinel exclusion + date filter
        var lstronQuery = _context.McLstrons
            .AsNoTracking()
            .Where(l => l.MALSTRON != 1000000000
                && l.NGAYTRON.HasValue
                && l.NGAYTRON.Value >= from
                && l.NGAYTRON.Value < nextDay);

        // 3-branch station scoping (mirrors BuildViewModel in ThongKeController)
        int? stationId = _tenantContext.StationId;
        List<int> tenantStationIds = new();
        if (stationId.HasValue)
        {
            lstronQuery = lstronQuery.Where(l => l.MATRAM == stationId.Value);
        }
        else if (_tenantContext.IsTenantAdmin)
        {
            var tenantId = _tenantContext.TenantId;
            tenantStationIds = await _context.McTramtrons
                .AsNoTracking()
                .Where(t => t.MACHUTRAM == tenantId)
                .Select(t => t.MATRAM)
                .ToListAsync();
            lstronQuery = lstronQuery.Where(l => tenantStationIds.Contains(l.MATRAM));
        }

        var isAllStation = !stationId.HasValue;
        var batchRows = lstronQuery.Join(
            _context.McLschitietmetrons.AsNoTracking(),
            l => l.STTLSTRON, ct => ct.STTLSTRON,
            (l, ct) => new { l.NGAYTRON, l.MATRAM, M3 = (double?)ct.M3METRON ?? 0.0 });

        List<string> labels;
        List<double> values;

        if (isAllStation)
        {
            // Load ALL stations in scope so stations with no data show as 0 (not omitted)
            var allStationsQuery = _context.McTramtrons.AsNoTracking();
            if (_tenantContext.IsTenantAdmin && tenantStationIds.Count > 0)
                allStationsQuery = allStationsQuery.Where(t => tenantStationIds.Contains(t.MATRAM));
            var allStations = await allStationsQuery
                .OrderBy(t => t.SOTRAM).ThenBy(t => t.TENTRAM)
                .Select(t => new { t.MATRAM, Name = t.TENTRAM ?? $"Trạm {t.MATRAM}" })
                .ToListAsync();

            var batchGrouped = await batchRows
                .GroupBy(x => x.MATRAM)
                .Select(g => new { StationId = g.Key, TotalM3 = g.Sum(x => x.M3) })
                .ToListAsync();
            var batchLookup = batchGrouped.ToDictionary(g => g.StationId, g => g.TotalM3);

            labels = allStations.Select(t => t.Name).ToList();
            values = allStations.Select(t => Math.Round(
                batchLookup.TryGetValue(t.MATRAM, out var m3) ? m3 : 0.0, 2)).ToList();
        }
        else if ((to - from).TotalDays <= 31)
        {
            var grouped = await batchRows
                .Where(x => x.NGAYTRON.HasValue)
                .GroupBy(x => x.NGAYTRON!.Value.Date)
                .Select(g => new { Date = g.Key, TotalM3 = g.Sum(x => x.M3) })
                .OrderBy(x => x.Date)
                .ToListAsync();
            labels = grouped.Select(g => g.Date.ToString("dd/MM", System.Globalization.CultureInfo.InvariantCulture)).ToList();
            values = grouped.Select(g => Math.Round(g.TotalM3, 2)).ToList();
        }
        else
        {
            // Weekly — materialize first to avoid EF translation failure (Pitfall 5)
            var raw = await batchRows
                .Where(x => x.NGAYTRON.HasValue)
                .Select(x => new { Date = x.NGAYTRON!.Value, M3 = x.M3 })
                .ToListAsync();
            var grouped = raw
                .GroupBy(x => new {
                    Year = System.Globalization.ISOWeek.GetYear(x.Date),
                    Week = System.Globalization.ISOWeek.GetWeekOfYear(x.Date)
                })
                .Select(g => new { g.Key.Year, g.Key.Week, TotalM3 = g.Sum(x => x.M3) })
                .OrderBy(g => g.Year).ThenBy(g => g.Week).ToList();
            labels = grouped.Select(g => $"Tuần {g.Week}/{g.Year}").ToList();
            values = grouped.Select(g => Math.Round(g.TotalM3, 2)).ToList();
        }

        model.ChartLabelsJson = JsonSerializer.Serialize(labels);
        model.ChartValuesJson = JsonSerializer.Serialize(values);
    }

    /// <summary>
    /// Build station status list matching the original frmMain DataGridView logic.
    ///
    /// Original WinForms approach:
    ///   1. loadstartstatus() captures each station's STATUS value on form load
    ///   2. Timer periodically re-reads STATUS values
    ///   3. If STATUS changed → "kết nối" (active); unchanged → "mất kết nối" (inactive)
    ///
    /// Web adaptation:
    ///   - We use IMemoryCache to store STATUS snapshots (equivalent to trangthaistatusint)
    ///   - On each page load, compare current STATUS with cached snapshot
    ///   - If STATUS changed → station is active; if same → check if there's today's activity
    ///   - After comparison, update the snapshot cache (equivalent to calling loadstartstatus() again)
    /// </summary>
    private async Task<List<StationStatusViewModel>> BuildStationStatusesAsync(
        DateTime today, DateTime tomorrow, List<int>? stationIds)
    {
        // Load all stations in scope
        var stationsQuery = _context.McTramtrons.AsNoTracking();
        if (stationIds != null)
            stationsQuery = stationsQuery.Where(t => stationIds.Contains(t.MATRAM));

        var stations = await stationsQuery
            .OrderBy(t => t.SOTRAM)
            .ThenBy(t => t.TENTRAM)
            .Select(t => new
            {
                t.MATRAM,
                t.TENTRAM,
                t.CONGSUAT,
                t.DIADIEM,
                t.SOTRAM,
                t.STATUS,
                t.STATUS_UPDATED_AT,
                t.TONTAI
            })
            .ToListAsync();

        // ── Today's mixing activity per station (for display columns + fallback status) ──
        var todayBatchQuery = _context.McLstrons
            .AsNoTracking()
            .Where(l => l.MALSTRON != 1000000000
                && l.NGAYTRON.HasValue
                && l.NGAYTRON.Value >= today
                && l.NGAYTRON.Value < tomorrow);

        if (stationIds != null)
            todayBatchQuery = todayBatchQuery.Where(l => stationIds.Contains(l.MATRAM));

        // Aggregate per station: total m³, last batch info
        var stationActivity = await todayBatchQuery
            .GroupBy(l => l.MATRAM)
            .Select(g => new
            {
                MATRAM = g.Key,
                TotalM3 = g.SelectMany(l => l.LschitietmetronList)
                    .Sum(d => (double?)(d.M3METRON ?? 0f)) ?? 0,
                // Last batch (most recent by STTLSTRON)
                LastBatch = g.OrderByDescending(l => l.STTLSTRON).FirstOrDefault()
            })
            .ToListAsync();

        // Get last batch details (customer name via Lsdathang)
        var lastBatchIds = stationActivity
            .Where(a => a.LastBatch != null)
            .Select(a => a.LastBatch!.STTLSTRON)
            .ToList();

        var lastBatchDetails = await _context.McLstrons
            .AsNoTracking()
            .Where(l => lastBatchIds.Contains(l.STTLSTRON))
            .Include(l => l.Lsdathang)
            .Include(l => l.LschitietmetronList)
            .Select(l => new
            {
                l.STTLSTRON,
                l.MATRAM,
                l.BIENSO,
                l.TENMACBETONG,
                CustomerName = l.Lsdathang != null ? l.Lsdathang.TENKHACHHANG : null,
                M3 = l.LschitietmetronList.Sum(d => (double?)(d.M3METRON ?? 0f)) ?? 0
            })
            .ToDictionaryAsync(x => x.MATRAM);

        // Build result list
        var activityLookup = stationActivity.ToDictionary(a => a.MATRAM);
        var result = new List<StationStatusViewModel>();

        foreach (var station in stations)
        {
            var vm = new StationStatusViewModel
            {
                MATRAM = station.MATRAM,
                TENTRAM = station.TENTRAM ?? "",
                CONGSUAT = station.CONGSUAT,
                DIADIEM = station.DIADIEM,
                SOTRAM = station.SOTRAM,
                StatusValue = station.STATUS,
                TONTAI = station.TONTAI ?? true
            };

            if (activityLookup.TryGetValue(station.MATRAM, out var activity))
            {
                vm.TotalM3Today = activity.TotalM3;
            }

            if (lastBatchDetails.TryGetValue(station.MATRAM, out var detail))
            {
                vm.LastCustomer = detail.CustomerName;
                vm.LastVehicle = detail.BIENSO;
                vm.LastGrade = detail.TENMACBETONG;
                vm.LastBatchM3 = detail.M3;
            }

            // Determine active status:
            // STATUS_UPDATED_AT within 2 minutes → kết nối; otherwise → mất kết nối
            // Station disabled (TONTAI = false) → always inactive
            if (!(station.TONTAI ?? true))
            {
                vm.IsActive = false;
            }
            else if (station.STATUS_UPDATED_AT.HasValue
                && (DateTime.Now - station.STATUS_UPDATED_AT.Value).TotalMinutes <= 2)
            {
                vm.IsActive = true;
            }
            else
            {
                vm.IsActive = false;
            }

            result.Add(vm);
        }

        return result;
    }
}
