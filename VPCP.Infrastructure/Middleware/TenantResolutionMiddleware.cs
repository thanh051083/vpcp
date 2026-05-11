using System.Security.Claims;
using VPCP.Core.Constants;
using VPCP.Core.Entities;
using VPCP.Infrastructure.Data;
using VPCP.Infrastructure.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace VPCP.Infrastructure.Middleware;

public class TenantResolutionMiddleware
{
    private readonly RequestDelegate _next;

    public TenantResolutionMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context, TenantContext tenantContext,
        AppDbContext dbContext, UserManager<AppUser> userManager)
    {
        // Skip tenant resolution for error handler re-execution paths.
        // When UseExceptionHandler re-executes to /Error/Handle, the DB may be down —
        // attempting tenant resolution would throw and kill the error page.
        var path = context.Request.Path.Value ?? "";
        if (path.StartsWith("/Error/", StringComparison.OrdinalIgnoreCase))
        {
            await _next(context);
            return;
        }

        try
        {
            if (context.User.Identity?.IsAuthenticated == true)
            {
                var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
                if (userId != null && int.TryParse(userId, out var uid))
                {
                    var user = await dbContext.Users
                        .AsNoTracking()
                        .Include(u => u.Tenant)
                        .FirstOrDefaultAsync(u => u.Id == uid);

                    if (user != null)
                    {
                        tenantContext.SetTenant(user.TenantId, user.Tenant?.Name);

                        var isSuperAdmin = await userManager.IsInRoleAsync(user, SystemRoles.SuperAdmin);
                        var isTenantAdmin = await userManager.IsInRoleAsync(user, SystemRoles.TenantAdmin);
                        tenantContext.SetSuperAdmin(isSuperAdmin);
                        tenantContext.SetTenantAdmin(isTenantAdmin);

                        // Sync mode resolution — read from first station of current tenant.
                        // All stations in a tenant share the same sync settings.
                        var syncStation = await dbContext.Set<VPCP.Core.Entities.Legacy.McTramtron>()
                            .AsNoTracking()
                            .Where(s => s.MACHUTRAM == tenantContext.TenantId)
                            .OrderBy(s => s.MATRAM)
                            .Select(s => new { s.KIEUDONGBO, s.KIEUDONGBOMAC })
                            .FirstOrDefaultAsync();
                        if (syncStation != null)
                        {
                            tenantContext.SetSyncModes(
                                syncStation.KIEUDONGBO ?? 0,
                                syncStation.KIEUDONGBOMAC ?? 0);
                        }

                        // SuperAdmin can switch tenant view via session
                        var selectedTenantId = context.Session.GetString("SelectedTenantId");
                        if (isSuperAdmin && !string.IsNullOrEmpty(selectedTenantId) &&
                            int.TryParse(selectedTenantId, out var stid))
                        {
                            var selectedTenant = await dbContext.Tenants
                                .AsNoTracking()
                                .FirstOrDefaultAsync(t => t.Id == stid);
                            if (selectedTenant != null)
                            {
                                tenantContext.SetTenant(selectedTenant.Id, selectedTenant.Name);
                            }
                        }

                        // Station resolution from session
                        var selectedStationId = context.Session.GetString("SelectedStationId");
                        if (!string.IsNullOrEmpty(selectedStationId) &&
                            int.TryParse(selectedStationId, out var stationId))
                        {
                            var station = await dbContext.Set<VPCP.Core.Entities.Legacy.McTramtron>()
                                .AsNoTracking()
                                .FirstOrDefaultAsync(s => s.MATRAM == stationId);

                            // Verify station belongs to user's current tenant (or user is SuperAdmin)
                            if (station != null &&
                                (isSuperAdmin || station.MACHUTRAM == tenantContext.TenantId))
                            {
                                tenantContext.SetStation(station.MATRAM, station.TENTRAM);
                            }
                            else
                            {
                                // Station doesn't exist or doesn't belong to tenant — clear session
                                context.Session.Remove("SelectedStationId");
                            }
                        }
                    }
                }
            }
        }
        catch (Exception)
        {
            // Tenant resolution failed (likely DB unavailable).
            // Continue with empty tenant context — the request will either:
            // (a) fail at the controller level and get caught by UseExceptionHandler, or
            // (b) proceed as unauthenticated/no-tenant which is safe for error pages.
            // Do not re-throw — that would prevent UseExceptionHandler from rendering.
        }

        await _next(context);
    }
}
