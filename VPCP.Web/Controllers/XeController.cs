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
[HasPermission(PermissionCodes.DanhMucView)]
public class XeController : Controller
{
    private readonly AppDbContext _context;
    private readonly IAuditService _auditService;
    private readonly ITenantContext _tenantContext;
    private readonly IStringLocalizer<SharedResources> _localizer;

    public XeController(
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
        var query = _context.McXes.AsNoTracking();

        // Tenant scoping via MACHUTRAM
        if (!_tenantContext.IsSuperAdmin)
            query = query.Where(x => x.MACHUTRAM == _tenantContext.TenantId);

        // Station filter from sidebar
        if (_tenantContext.StationId.HasValue)
            query = query.Where(x => x.MATRAM == _tenantContext.StationId.Value);

        var stationLookup = await GetStationLookupAsync();

        var items = await query
            .OrderBy(x => x.BIENSO)
            .Select(x => new XeViewModel
            {
                MAXE = x.MAXE,
                BIENSO = x.BIENSO ?? "",
                TENLAIXE = x.TENLAIXE,
                MABX = x.MABX,
                MATRAM = x.MATRAM,
                MACHUTRAM = x.MACHUTRAM ?? 0
            })
            .ToListAsync();

        foreach (var item in items)
            item.TenTram = item.MATRAM.HasValue && stationLookup.TryGetValue(item.MATRAM.Value, out var name) ? name : null;

        ViewBag.CanEdit = _tenantContext.CanEditDanhMuc;
        return View(items);
    }

    [HasPermission(PermissionCodes.DanhMucCreate)]
    public IActionResult Create()
    {
        var syncGuard = SyncModeGuard(); if (syncGuard != null) return syncGuard;
        if (!_tenantContext.StationId.HasValue)
        {
            TempData["Warning"] = _localizer["Xe_SelectStation"].Value;
            return RedirectToAction(nameof(Index));
        }
        return View(new XeViewModel { MATRAM = _tenantContext.StationId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [HasPermission(PermissionCodes.DanhMucCreate)]
    public async Task<IActionResult> Create(XeViewModel model)
    {
        var syncGuard = SyncModeGuard(); if (syncGuard != null) return syncGuard;
        if (!ModelState.IsValid)
            return View(model);

        // Trim string fields
        model.BIENSO = model.BIENSO.Trim();
        model.TENLAIXE = model.TENLAIXE?.Trim();

        // Duplicate check: same BIENSO in same MATRAM
        var nameUpper = model.BIENSO.ToUpper();
        var duplicateExists = await _context.McXes.AnyAsync(x =>
            x.MATRAM == model.MATRAM &&
            x.BIENSO != null &&
            x.BIENSO.Trim().ToUpper() == nameUpper);
        if (duplicateExists)
        {
            ModelState.AddModelError("BIENSO", "Biển số xe đã tồn tại trong trạm này.");
            return View(model);
        }

        // Auto-code: next sequential MABX within station
        var maxCode = await _context.McXes
            .Where(x => x.MATRAM == model.MATRAM)
            .MaxAsync(x => (int?)x.MABX) ?? 0;

        var entity = new VPCP.Core.Entities.Legacy.McXe
        {
            BIENSO = model.BIENSO,
            TENLAIXE = model.TENLAIXE,
            MABX = maxCode + 1,
            MATRAM = model.MATRAM,
            MACHUTRAM = _tenantContext.TenantId ?? 0,
            ISSYNC = null,
            SYSCCHENGE = null
        };

        _context.McXes.Add(entity);
        await _context.SaveChangesAsync();

        await _auditService.LogAsync(AuditActions.CreateXe, "McXe", entity.MAXE.ToString(),
            newValues: new { entity.BIENSO, entity.MATRAM });

        TempData["Success"] = _localizer["Xe_Created", model.BIENSO].Value;
        return RedirectToAction(nameof(Index));
    }

    [HasPermission(PermissionCodes.DanhMucEdit)]
    public async Task<IActionResult> Edit(int id)
    {
        var syncGuard = SyncModeGuard(); if (syncGuard != null) return syncGuard;
        var entity = await FindWithScopeAsync(id);
        if (entity == null) return NotFound();

        var stationName = entity.MATRAM.HasValue
            ? await _context.McTramtrons.Where(s => s.MATRAM == entity.MATRAM.Value).Select(s => s.TENTRAM).FirstOrDefaultAsync()
            : null;

        return View("Create", new XeViewModel
        {
            MAXE = entity.MAXE,
            BIENSO = entity.BIENSO ?? "",
            TENLAIXE = entity.TENLAIXE,
            MABX = entity.MABX,
            MATRAM = entity.MATRAM,
            MACHUTRAM = entity.MACHUTRAM ?? 0,
            TenTram = stationName
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [HasPermission(PermissionCodes.DanhMucEdit)]
    public async Task<IActionResult> Edit(XeViewModel model)
    {
        var syncGuard = SyncModeGuard(); if (syncGuard != null) return syncGuard;
        if (!ModelState.IsValid)
            return View("Create", model);

        // Trim string fields
        model.BIENSO = model.BIENSO.Trim();
        model.TENLAIXE = model.TENLAIXE?.Trim();

        // Duplicate check: same BIENSO in same MATRAM, excluding self
        var nameUpper = model.BIENSO.ToUpper();
        var duplicateExists = await _context.McXes.AnyAsync(x =>
            x.MAXE != model.MAXE &&
            x.MATRAM == model.MATRAM &&
            x.BIENSO != null &&
            x.BIENSO.Trim().ToUpper() == nameUpper);
        if (duplicateExists)
        {
            ModelState.AddModelError("BIENSO", "Biển số xe đã tồn tại trong trạm này.");
            return View("Create", model);
        }

        var entity = await FindWithScopeAsync(model.MAXE);
        if (entity == null) return NotFound();

        entity.BIENSO = model.BIENSO;
        entity.TENLAIXE = model.TENLAIXE;
        // Keep existing MABX and MATRAM — do NOT overwrite
        entity.ISSYNC = null;
        entity.SYSCCHENGE = null;

        await _context.SaveChangesAsync();

        await _auditService.LogAsync(AuditActions.UpdateXe, "McXe", entity.MAXE.ToString());

        TempData["Success"] = _localizer["Xe_Updated", model.BIENSO].Value;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [HasPermission(PermissionCodes.DanhMucDelete)]
    public async Task<IActionResult> Delete(int id)
    {
        var syncGuard = SyncModeGuard(); if (syncGuard != null) return syncGuard;
        var entity = await FindWithScopeAsync(id);
        if (entity == null) return NotFound();

        _context.McXes.Remove(entity);
        await _context.SaveChangesAsync();

        await _auditService.LogAsync(AuditActions.DeleteXe, "McXe", id.ToString());

        TempData["Success"] = _localizer["Xe_Deleted"].Value;
        return RedirectToAction(nameof(Index));
    }

    // ── Helpers ──

    private async Task<VPCP.Core.Entities.Legacy.McXe?> FindWithScopeAsync(int id)
    {
        var entity = await _context.McXes.FindAsync(id);
        if (entity == null) return null;

        if (!_tenantContext.IsSuperAdmin && entity.MACHUTRAM != _tenantContext.TenantId)
            return null;

        return entity;
    }

    private async Task<Dictionary<int, string>> GetStationLookupAsync()
    {
        var stationQuery = _context.McTramtrons.AsNoTracking();
        if (!_tenantContext.IsSuperAdmin)
            stationQuery = stationQuery.Where(s => s.MACHUTRAM == _tenantContext.TenantId);

        return await stationQuery.ToDictionaryAsync(s => s.MATRAM, s => s.TENTRAM ?? "");
    }

    /// <summary>
    /// Guard: returns redirect if sync mode is "từ trạm" (readonly).
    /// Original WinForms logic: kieudongboDM == 1 → disable CUD buttons.
    /// </summary>
    private IActionResult? SyncModeGuard()
    {
        if (!_tenantContext.IsSuperAdmin && !_tenantContext.CanEditDanhMuc)
        {
            TempData["Error"] = _localizer["Shared_SyncModeRestriction"].Value;
            return RedirectToAction(nameof(Index));
        }
        return null;
    }
}

