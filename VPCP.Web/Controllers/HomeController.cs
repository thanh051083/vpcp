using System.Security.Claims;
using VPCP.Core.Interfaces;
using VPCP.Infrastructure.Data;
using VPCP.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace VPCP.Web.Controllers;

[Authorize]
public class HomeController : Controller
{
    private readonly AppDbContext _context;
    private readonly ITenantContext _tenantContext;

    public HomeController(AppDbContext context, ITenantContext tenantContext)
    {
        _context = context;
        _tenantContext = tenantContext;
    }

    public async Task<IActionResult> Index()
    {
        var model = new DashboardViewModel();
        var currentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        int? uid = currentUserId != null ? int.Parse(currentUserId) : null;

        if (_tenantContext.IsSuperAdmin)
        {
            model.TotalTenants = await _context.Tenants.CountAsync();
            model.TotalUsers = await _context.Users.CountAsync();
            model.TotalGroups = await _context.Groups.CountAsync();
            model.TotalRoles = await _context.Roles.CountAsync();
            model.ActiveUsers = await _context.Users.CountAsync(u => u.IsActive);

            // SuperAdmin sees all recent activity
            model.RecentActivities = await _context.AuditLogs
                .OrderByDescending(a => a.Timestamp)
                .Take(20)
                .Select(a => new AuditLogViewModel
                {
                    Id = a.Id, UserName = a.UserName, Action = a.Action,
                    EntityType = a.EntityType, IpAddress = a.IpAddress, Timestamp = a.Timestamp
                })
                .ToListAsync();
        }
        else if (_tenantContext.IsTenantAdmin)
        {
            var tenantId = _tenantContext.TenantId;
            model.TotalUsers = await _context.Users.CountAsync(u => u.TenantId == tenantId);
            model.TotalGroups = await _context.Groups.CountAsync(g => g.TenantId == tenantId);
            model.TotalRoles = await _context.Roles.CountAsync(r => r.TenantId == tenantId && !r.IsSystemRole);
            model.ActiveUsers = await _context.Users.CountAsync(u => u.TenantId == tenantId && u.IsActive);

            // TenantAdmin sees all activity within their tenant
            model.RecentActivities = await _context.AuditLogs
                .Where(a => a.TenantId == tenantId)
                .OrderByDescending(a => a.Timestamp)
                .Take(20)
                .Select(a => new AuditLogViewModel
                {
                    Id = a.Id, UserName = a.UserName, Action = a.Action,
                    EntityType = a.EntityType, IpAddress = a.IpAddress, Timestamp = a.Timestamp
                })
                .ToListAsync();
        }
        else
        {
            var tenantId = _tenantContext.TenantId;
            model.TotalUsers = await _context.Users.CountAsync(u => u.TenantId == tenantId);
            model.TotalGroups = await _context.Groups.CountAsync(g => g.TenantId == tenantId);
            model.TotalRoles = await _context.Roles.CountAsync(r => r.TenantId == tenantId && !r.IsSystemRole);
            model.ActiveUsers = await _context.Users.CountAsync(u => u.TenantId == tenantId && u.IsActive);

            // Regular user: only their own activity
            model.RecentActivities = await _context.AuditLogs
                .Where(a => a.UserId == uid)
                .OrderByDescending(a => a.Timestamp)
                .Take(20)
                .Select(a => new AuditLogViewModel
                {
                    Id = a.Id, UserName = a.UserName, Action = a.Action,
                    EntityType = a.EntityType, IpAddress = a.IpAddress, Timestamp = a.Timestamp
                })
                .ToListAsync();
        }

        ViewBag.IsSuperAdmin = _tenantContext.IsSuperAdmin;
        return View(model);
    }

    // Error handling is now in ErrorController — see /Error/Handle and /Error/Status/{code}
}
