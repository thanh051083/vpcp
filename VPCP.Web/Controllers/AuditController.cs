using VPCP.Core.Constants;
using VPCP.Core.Interfaces;
using VPCP.Infrastructure.Authorization;
using VPCP.Infrastructure.Data;
using VPCP.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace VPCP.Web.Controllers;

[Authorize]
[HasPermission(PermissionCodes.AuditView)]
public class AuditController : Controller
{
    private readonly AppDbContext _context;
    private readonly ITenantContext _tenantContext;

    public AuditController(AppDbContext context, ITenantContext tenantContext)
    {
        _context = context;
        _tenantContext = tenantContext;
    }

    public async Task<IActionResult> Index(
        [FromQuery(Name = "act")] string? act,
        [FromQuery] string? user,
        [FromQuery] int? tenantId,
        [FromQuery] string? timeFilter = "this_month",
        [FromQuery] DateTime? from = null,
        [FromQuery] DateTime? to = null,
        [FromQuery] int page = 1)
    {
        var (fromDate, toDate, effectiveFilter) = VPCP.Web.Helpers.DateRangeHelper.Resolve(
            timeFilter == "custom" ? "custom" : timeFilter,
            from, to);

        var query = _context.AuditLogs.AsNoTracking().AsQueryable();

        // Tenant scoping
        if (!_tenantContext.IsSuperAdmin)
        {
            query = query.Where(a => a.TenantId == _tenantContext.TenantId);
        }
        else if (tenantId.HasValue)
        {
            query = query.Where(a => a.TenantId == tenantId.Value);
        }

        // Filters
        if (!string.IsNullOrEmpty(act))
            query = query.Where(a => a.Action == act);
        if (!string.IsNullOrEmpty(user))
            query = query.Where(a => a.UserName != null && a.UserName.Contains(user));
        query = query.Where(a => a.Timestamp >= fromDate && a.Timestamp <= toDate.AddDays(1));

        var pageSize = 50;
        var total = await query.CountAsync();

        var logs = await query
            .OrderByDescending(a => a.Timestamp)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(a => new AuditLogViewModel
            {
                Id = a.Id,
                UserName = a.UserName,
                Action = a.Action,
                EntityType = a.EntityType,
                EntityId = a.EntityId,
                IpAddress = a.IpAddress,
                Timestamp = a.Timestamp,
                TenantId = a.TenantId
            })
            .ToListAsync();

        // Dropdown data
        ViewBag.ActionList = AuditActions.All;
        ViewBag.CurrentPage = page;
        ViewBag.TotalPages = (int)Math.Ceiling(total / (double)pageSize);
        ViewBag.TotalCount = total;
        ViewBag.FilterAction = act;
        ViewBag.FilterUser = user;
        ViewBag.FilterTenantId = tenantId;
        ViewBag.TimeFilter = effectiveFilter;
        ViewBag.FilterFrom = fromDate;
        ViewBag.FilterTo = toDate;
        ViewBag.IsSuperAdmin = _tenantContext.IsSuperAdmin;

        // Tenant list for SuperAdmin filter
        if (_tenantContext.IsSuperAdmin)
        {
            ViewBag.Tenants = await _context.Tenants
                .AsNoTracking()
                .OrderBy(t => t.Name)
                .Select(t => new { t.Id, t.Name })
                .ToListAsync();
        }

        return View(logs);
    }
}
