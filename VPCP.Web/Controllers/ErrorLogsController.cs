using VPCP.Core.Constants;
using VPCP.Infrastructure.Authorization;
using VPCP.Infrastructure.Data;
using VPCP.Web.Resources;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

namespace VPCP.Web.Controllers;

[Authorize]
[HasPermission(PermissionCodes.ErrorLogsView)]
public class ErrorLogsController : Controller
{
    private readonly AppDbContext _context;
    private readonly IStringLocalizer<SharedResources> _localizer;

    public ErrorLogsController(AppDbContext context, IStringLocalizer<SharedResources> localizer)
    {
        _context = context;
        _localizer = localizer;
    }

    public async Task<IActionResult> Index(
        [FromQuery] string? level,
        [FromQuery] int? statusCode,
        [FromQuery] string? search,
        [FromQuery] string? timeFilter = "this_month",
        [FromQuery] DateTime? from = null,
        [FromQuery] DateTime? to = null,
        [FromQuery] int page = 1)
    {
        var (fromDate, toDate, effectiveFilter) = VPCP.Web.Helpers.DateRangeHelper.Resolve(timeFilter, from, to);

        var query = _context.ErrorLogs.AsNoTracking().AsQueryable();

        if (!string.IsNullOrEmpty(level))
            query = query.Where(e => e.Level == level);
        if (statusCode.HasValue)
            query = query.Where(e => e.StatusCode == statusCode.Value);
        if (!string.IsNullOrEmpty(search))
            query = query.Where(e => e.Message.Contains(search) ||
                (e.RequestPath != null && e.RequestPath.Contains(search)) ||
                (e.ExceptionType != null && e.ExceptionType.Contains(search)));
        query = query.Where(e => e.Timestamp >= fromDate && e.Timestamp <= toDate.AddDays(1));

        var pageSize = 50;
        var total = await query.CountAsync();

        var logs = await query
            .OrderByDescending(e => e.Timestamp)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        // Stats
        ViewBag.TotalErrors = await _context.ErrorLogs.CountAsync();
        ViewBag.TodayErrors = await _context.ErrorLogs
            .CountAsync(e => e.Timestamp >= DateTime.Now.Date);
        ViewBag.CriticalCount = await _context.ErrorLogs
            .CountAsync(e => e.Level == "Critical");
        ViewBag.WarningCount = await _context.ErrorLogs
            .CountAsync(e => e.Level == "Warning");

        ViewBag.CurrentPage = page;
        ViewBag.TotalPages = (int)Math.Ceiling(total / (double)pageSize);
        ViewBag.TotalCount = total;
        ViewBag.FilterLevel = level;
        ViewBag.FilterStatusCode = statusCode;
        ViewBag.FilterSearch = search;
        ViewBag.TimeFilter = effectiveFilter;
        ViewBag.FilterFrom = fromDate;
        ViewBag.FilterTo = toDate;

        return View(logs);
    }

    public async Task<IActionResult> Detail(long id)
    {
        var log = await _context.ErrorLogs.AsNoTracking().FirstOrDefaultAsync(e => e.Id == id);
        if (log == null) return NotFound();
        return View(log);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Clear()
    {
        var deleted = await _context.ErrorLogs.ExecuteDeleteAsync();
        TempData["Success"] = _localizer["ErrorLogs_Cleaned", deleted].Value;
        return RedirectToAction(nameof(Index));
    }
}
