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
public class PhuGiaController : Controller
{
    private readonly AppDbContext _context;
    private readonly IAuditService _auditService;
    private readonly ITenantContext _tenantContext;
    private readonly IStringLocalizer<SharedResources> _localizer;

    public PhuGiaController(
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
        var query = _context.McPhugias.AsNoTracking();

        // No MACHUTRAM — tenant scoping via station list
        if (!_tenantContext.IsSuperAdmin)
        {
            var tenantStationIds = await _context.McTramtrons.AsNoTracking()
                .Where(s => s.MACHUTRAM == _tenantContext.TenantId)
                .Select(s => (int?)s.MATRAM)
                .ToListAsync();
            query = query.Where(p => !p.MATRAM.HasValue || tenantStationIds.Contains(p.MATRAM));
        }

        // Station filter from sidebar
        if (_tenantContext.StationId.HasValue)
            query = query.Where(p => p.MATRAM == _tenantContext.StationId.Value);

        var stationLookup = await GetStationLookupAsync();

        var items = await query
            .OrderBy(p => p.TENPG)
            .Select(p => new PhuGiaViewModel
            {
                MAPG = p.MAPG,
                TENPG = p.TENPG ?? "",
                MAPHUGIA = p.MAPHUGIA,
                MATRAM = p.MATRAM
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
            TempData["Warning"] = _localizer["PhuGia_SelectStation"].Value;
            return RedirectToAction(nameof(Index));
        }
        return View(new PhuGiaViewModel { MATRAM = _tenantContext.StationId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [HasPermission(PermissionCodes.DanhMucCreate)]
    public async Task<IActionResult> Create(PhuGiaViewModel model)
    {
        var syncGuard = SyncModeGuard(); if (syncGuard != null) return syncGuard;
        if (!ModelState.IsValid)
            return View(model);

        // Trim string fields
        model.TENPG = model.TENPG.Trim();

        // Duplicate check: same TENPG in same MATRAM
        var nameUpper = model.TENPG.ToUpper();
        var duplicateExists = await _context.McPhugias.AnyAsync(x =>
            x.MATRAM == model.MATRAM &&
            x.TENPG != null &&
            x.TENPG.Trim().ToUpper() == nameUpper);
        if (duplicateExists)
        {
            ModelState.AddModelError("TENPG", "Tên phụ gia đã tồn tại trong trạm này.");
            return View(model);
        }

        // Auto-code: next sequential MAPHUGIA within station
        var maxCode = await _context.McPhugias
            .Where(x => x.MATRAM == model.MATRAM)
            .MaxAsync(x => (int?)x.MAPHUGIA) ?? 0;

        var entity = new VPCP.Core.Entities.Legacy.McPhugia
        {
            TENPG = model.TENPG,
            MAPHUGIA = maxCode + 1,
            MATRAM = model.MATRAM,
            ISSYNC = null,
            SYSCCHENGE = null
        };

        _context.McPhugias.Add(entity);
        await _context.SaveChangesAsync();

        await _auditService.LogAsync(AuditActions.CreatePhuGia, "McPhugia", entity.MAPG.ToString(),
            newValues: new { entity.TENPG, entity.MATRAM });

        TempData["Success"] = _localizer["PhuGia_Created", model.TENPG].Value;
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

        return View("Create", new PhuGiaViewModel
        {
            MAPG = entity.MAPG,
            TENPG = entity.TENPG ?? "",
            MAPHUGIA = entity.MAPHUGIA,
            MATRAM = entity.MATRAM,
            TenTram = stationName
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [HasPermission(PermissionCodes.DanhMucEdit)]
    public async Task<IActionResult> Edit(PhuGiaViewModel model)
    {
        var syncGuard = SyncModeGuard(); if (syncGuard != null) return syncGuard;
        if (!ModelState.IsValid)
            return View("Create", model);

        // Trim string fields
        model.TENPG = model.TENPG.Trim();

        // Duplicate check: same TENPG in same MATRAM, excluding self
        var nameUpper = model.TENPG.ToUpper();
        var duplicateExists = await _context.McPhugias.AnyAsync(x =>
            x.MAPG != model.MAPG &&
            x.MATRAM == model.MATRAM &&
            x.TENPG != null &&
            x.TENPG.Trim().ToUpper() == nameUpper);
        if (duplicateExists)
        {
            ModelState.AddModelError("TENPG", "Tên phụ gia đã tồn tại trong trạm này.");
            return View("Create", model);
        }

        var entity = await FindWithScopeAsync(model.MAPG);
        if (entity == null) return NotFound();

        entity.TENPG = model.TENPG;
        // Keep existing MAPHUGIA and MATRAM — do NOT overwrite
        entity.ISSYNC = null;
        entity.SYSCCHENGE = null;

        await _context.SaveChangesAsync();

        await _auditService.LogAsync(AuditActions.UpdatePhuGia, "McPhugia", entity.MAPG.ToString());

        TempData["Success"] = _localizer["PhuGia_Updated", model.TENPG].Value;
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

        _context.McPhugias.Remove(entity);
        await _context.SaveChangesAsync();

        await _auditService.LogAsync(AuditActions.DeletePhuGia, "McPhugia", id.ToString());

        TempData["Success"] = _localizer["PhuGia_Deleted"].Value;
        return RedirectToAction(nameof(Index));
    }

    // ── Helpers ──

    private async Task<VPCP.Core.Entities.Legacy.McPhugia?> FindWithScopeAsync(int id)
    {
        var entity = await _context.McPhugias.FindAsync(id);
        if (entity == null) return null;

        if (!_tenantContext.IsSuperAdmin)
        {
            var tenantStationIds = await _context.McTramtrons
                .Where(s => s.MACHUTRAM == _tenantContext.TenantId)
                .Select(s => s.MATRAM)
                .ToListAsync();

            if (entity.MATRAM.HasValue && !tenantStationIds.Contains(entity.MATRAM.Value))
                return null;
        }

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

