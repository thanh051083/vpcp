using VPCP.Core.Constants;
using VPCP.Core.Interfaces;
using VPCP.Infrastructure.Authorization;
using VPCP.Infrastructure.Data;
using VPCP.Web.Models;
using VPCP.Web.Resources;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

namespace VPCP.Web.Controllers;

[Authorize]
[HasPermission(PermissionCodes.CaiDatView)]
public class KieuDongBoController : Controller
{
    private readonly AppDbContext _context;
    private readonly IAuditService _auditService;
    private readonly ITenantContext _tenantContext;
    private readonly IStringLocalizer<SharedResources> _localizer;

    public KieuDongBoController(
        AppDbContext context,
        IAuditService auditService,
        ITenantContext tenantContext,
        IStringLocalizer<SharedResources> localizer)
    {
        _context = context;
        _auditService = auditService;
        _tenantContext = tenantContext;
        _localizer = localizer;
    }

    public async Task<IActionResult> Index()
    {
        // SuperAdmin without a selected tenant: query by station selection or all stations.
        // TenantAdmin / regular user: query by their tenant.
        var query = _context.McTramtrons.AsNoTracking();

        if (_tenantContext.StationId.HasValue)
        {
            // Specific station selected (sidebar) — read from that station
            query = query.Where(t => t.MATRAM == _tenantContext.StationId.Value);
        }
        else if (_tenantContext.TenantId.HasValue)
        {
            // Tenant context available (TenantAdmin, or SuperAdmin with selected tenant)
            query = query.Where(t => t.MACHUTRAM == _tenantContext.TenantId.Value);
        }
        // else: SuperAdmin without tenant selection → query ALL stations, show first one

        var firstStation = await query
            .OrderBy(t => t.MATRAM)
            .FirstOrDefaultAsync();

        var model = new KieuDongBoViewModel
        {
            KIEUDONGBO = firstStation?.KIEUDONGBO ?? 0,
            KIEUDONGBOMAC = firstStation?.KIEUDONGBOMAC ?? 0,
            KEYSEVER = firstStation?.KEYSEVER
        };

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [HasPermission(PermissionCodes.CaiDatEdit)]
    public async Task<IActionResult> Index(KieuDongBoViewModel model)
    {
        if (!ModelState.IsValid)
            return View(model);

        // Scope update to tenant's stations (same logic as GET)
        var stationQuery = _context.McTramtrons.AsQueryable();

        if (_tenantContext.StationId.HasValue)
        {
            stationQuery = stationQuery.Where(t => t.MATRAM == _tenantContext.StationId.Value);
        }
        else if (_tenantContext.TenantId.HasValue)
        {
            stationQuery = stationQuery.Where(t => t.MACHUTRAM == _tenantContext.TenantId.Value);
        }
        // else: SuperAdmin without tenant → update ALL stations

        var stations = await stationQuery.ToListAsync();

        foreach (var station in stations)
        {
            station.KIEUDONGBO = model.KIEUDONGBO;
            station.KIEUDONGBOMAC = model.KIEUDONGBOMAC;
            station.KEYSEVER = model.KEYSEVER?.Trim();
            station.ISSYNC = null;
        }

        await _context.SaveChangesAsync();

        var scopeLabel = _tenantContext.TenantId?.ToString() ?? "all";
        await _auditService.LogAsync("UpdateKieuDongBo", "Tenant", scopeLabel,
            newValues: new { model.KIEUDONGBO, model.KIEUDONGBOMAC, HasKeyServer = !string.IsNullOrEmpty(model.KEYSEVER), StationCount = stations.Count });

        TempData["Success"] = _localizer["KieuDongBo_Updated", stations.Count].Value;
        return RedirectToAction(nameof(Index));
    }
}
