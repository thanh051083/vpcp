using VPCP.Core.Interfaces;
using VPCP.Infrastructure.Data;
using VPCP.Web.Resources;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

namespace VPCP.Web.Controllers;

[Authorize]
public class StationController : Controller
{
    private readonly AppDbContext _context;
    private readonly ITenantContext _tenantContext;
    private readonly IStringLocalizer<SharedResources> _localizer;

    public StationController(AppDbContext context, ITenantContext tenantContext,
        IStringLocalizer<SharedResources> localizer)
    {
        _context = context;
        _tenantContext = tenantContext;
        _localizer = localizer;
    }

    /// <summary>
    /// Select a station and store it in session. Redirects back to referrer.
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> Select(int? stationId)
    {
        // "Tất cả trạm" sends empty/0 — treat as Clear
        if (!stationId.HasValue || stationId.Value == 0)
        {
            HttpContext.Session.Remove("SelectedStationId");
            return RedirectBack();
        }

        var station = await _context.McTramtrons
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.MATRAM == stationId.Value);

        if (station == null)
        {
            TempData["Error"] = _localizer["Station_NotFound"].Value;
            return RedirectBack();
        }

        // Verify access: station belongs to user's tenant or user is SuperAdmin
        if (!_tenantContext.IsSuperAdmin && station.MACHUTRAM != _tenantContext.TenantId)
        {
            TempData["Error"] = _localizer["Station_NoAccess"].Value;
            return RedirectBack();
        }

        HttpContext.Session.SetString("SelectedStationId", stationId.Value.ToString());
        TempData["Success"] = _localizer["Station_Selected", station.TENTRAM ?? ""].Value;
        return RedirectBack();
    }

    /// <summary>
    /// Clear station selection from session.
    /// </summary>
    [HttpPost]
    public IActionResult Clear()
    {
        HttpContext.Session.Remove("SelectedStationId");
        TempData["Success"] = _localizer["Station_Cleared"].Value;
        return RedirectBack();
    }

    /// <summary>
    /// Get current station info (JSON, for AJAX use).
    /// </summary>
    [HttpGet]
    public IActionResult Current()
    {
        return Json(new
        {
            stationId = _tenantContext.StationId,
            stationName = _tenantContext.StationName
        });
    }

    private IActionResult RedirectBack()
    {
        var referer = Request.Headers["Referer"].ToString();
        if (!string.IsNullOrEmpty(referer) && Url.IsLocalUrl(referer))
            return Redirect(referer);
        return RedirectToAction("Index", "Home");
    }
}
