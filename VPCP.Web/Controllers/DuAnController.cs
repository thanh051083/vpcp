using VPCP.Core.Constants;
using VPCP.Core.Interfaces;
using VPCP.Infrastructure.Authorization;
using VPCP.Infrastructure.Data;
using VPCP.Web.Models;
using VPCP.Web.Resources;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;

using Microsoft.EntityFrameworkCore;

namespace VPCP.Web.Controllers;

[Authorize]
[HasPermission(PermissionCodes.DanhMucView)]
public class DuAnController : Controller
{
    private readonly AppDbContext _context;
    private readonly IAuditService _auditService;
    private readonly ITenantContext _tenantContext;
    private readonly IStringLocalizer<SharedResources> _localizer;

    public DuAnController(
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
        var query = _context.McDuans.AsNoTracking();

        // No MACHUTRAM on McDuan — tenant scoping via station list
        if (!_tenantContext.IsSuperAdmin)
        {
            var tenantStationIds = await _context.McTramtrons.AsNoTracking()
                .Where(s => s.MACHUTRAM == _tenantContext.TenantId)
                .Select(s => (int?)s.MATRAM)
                .ToListAsync();
            query = query.Where(d => !d.MATRAM.HasValue || tenantStationIds.Contains(d.MATRAM));
        }

        // Station filter from sidebar
        if (_tenantContext.StationId.HasValue)
            query = query.Where(d => d.MATRAM == _tenantContext.StationId.Value);

        var stationLookup = await GetStationLookupAsync();

        var items = await query
            .OrderBy(d => d.TENDUAN)
            .Select(d => new DuAnViewModel
            {
                MADUAN = d.MADUAN,
                TENDUAN = d.TENDUAN ?? "",
                DIADIEMXD = d.DIADIEMXD,
                TENHANGMUC = d.TENHANGMUC,
                MADA = d.MADA,
                MATRAM = d.MATRAM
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
            TempData["Warning"] = _localizer["DuAn_SelectStation"].Value;
            return RedirectToAction(nameof(Index));
        }
        return View(new DuAnViewModel { MATRAM = _tenantContext.StationId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [HasPermission(PermissionCodes.DanhMucCreate)]
    public async Task<IActionResult> Create(DuAnViewModel model)
    {
        var syncGuard = SyncModeGuard(); if (syncGuard != null) return syncGuard;
        if (!ModelState.IsValid)
            return View(model);

        // Trim string fields
        model.TENDUAN = model.TENDUAN.Trim();
        model.DIADIEMXD = model.DIADIEMXD?.Trim();
        model.TENHANGMUC = model.TENHANGMUC?.Trim();

        // Duplicate check: composite TENDUAN + TENHANGMUC in same MATRAM
        var nameUpper = model.TENDUAN.ToUpper();
        var hangMucUpper = (model.TENHANGMUC ?? "").ToUpper();
        var duplicateExists = await _context.McDuans.AnyAsync(x =>
            x.MATRAM == model.MATRAM &&
            x.TENDUAN != null &&
            x.TENDUAN.Trim().ToUpper() == nameUpper &&
            (x.TENHANGMUC ?? "").Trim().ToUpper() == hangMucUpper);
        if (duplicateExists)
        {
            ModelState.AddModelError("TENDUAN", "Dự án với tên và hạng mục này đã tồn tại trong trạm.");
            return View(model);
        }

        // Auto-code: next sequential MADA within station
        var maxCode = await _context.McDuans
            .Where(x => x.MATRAM == model.MATRAM)
            .MaxAsync(x => (int?)x.MADA) ?? 0;

        var entity = new VPCP.Core.Entities.Legacy.McDuan
        {
            TENDUAN = model.TENDUAN,
            DIADIEMXD = model.DIADIEMXD,
            TENHANGMUC = model.TENHANGMUC,
            MADA = maxCode + 1,
            MATRAM = model.MATRAM,
            ISSYNC = null,
            SYSCCHENGE = null
        };

        _context.McDuans.Add(entity);
        await _context.SaveChangesAsync();

        await _auditService.LogAsync(AuditActions.CreateDuan, "McDuan", entity.MADUAN.ToString(),
            newValues: new { entity.TENDUAN, entity.MATRAM });

        TempData["Success"] = _localizer["DuAn_Created", model.TENDUAN].Value;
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

        return View("Create", new DuAnViewModel
        {
            MADUAN = entity.MADUAN,
            TENDUAN = entity.TENDUAN ?? "",
            DIADIEMXD = entity.DIADIEMXD,
            TENHANGMUC = entity.TENHANGMUC,
            MADA = entity.MADA,
            MATRAM = entity.MATRAM,
            TenTram = stationName
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [HasPermission(PermissionCodes.DanhMucEdit)]
    public async Task<IActionResult> Edit(DuAnViewModel model)
    {
        var syncGuard = SyncModeGuard(); if (syncGuard != null) return syncGuard;
        if (!ModelState.IsValid)
            return View("Create", model);

        // Trim string fields
        model.TENDUAN = model.TENDUAN.Trim();
        model.DIADIEMXD = model.DIADIEMXD?.Trim();
        model.TENHANGMUC = model.TENHANGMUC?.Trim();

        // Duplicate check: composite TENDUAN + TENHANGMUC in same MATRAM, excluding self
        var nameUpper = model.TENDUAN.ToUpper();
        var hangMucUpper = (model.TENHANGMUC ?? "").ToUpper();
        var duplicateExists = await _context.McDuans.AnyAsync(x =>
            x.MADUAN != model.MADUAN &&
            x.MATRAM == model.MATRAM &&
            x.TENDUAN != null &&
            x.TENDUAN.Trim().ToUpper() == nameUpper &&
            (x.TENHANGMUC ?? "").Trim().ToUpper() == hangMucUpper);
        if (duplicateExists)
        {
            ModelState.AddModelError("TENDUAN", "Dự án với tên và hạng mục này đã tồn tại trong trạm.");
            return View("Create", model);
        }

        var entity = await FindWithScopeAsync(model.MADUAN);
        if (entity == null) return NotFound();

        entity.TENDUAN = model.TENDUAN;
        entity.DIADIEMXD = model.DIADIEMXD;
        entity.TENHANGMUC = model.TENHANGMUC;
        // Keep existing MADA and MATRAM — do NOT overwrite
        entity.ISSYNC = null;
        entity.SYSCCHENGE = null;

        await _context.SaveChangesAsync();

        await _auditService.LogAsync(AuditActions.UpdateDuan, "McDuan", entity.MADUAN.ToString());

        TempData["Success"] = _localizer["DuAn_Updated", model.TENDUAN].Value;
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

        _context.McDuans.Remove(entity);
        await _context.SaveChangesAsync();

        await _auditService.LogAsync(AuditActions.DeleteDuan, "McDuan", id.ToString());

        TempData["Success"] = _localizer["DuAn_Deleted"].Value;
        return RedirectToAction(nameof(Index));
    }

    // ── Helpers ──

    /// <summary>
    /// Find entity with tenant scope. No MACHUTRAM — scope via station membership.
    /// </summary>
    private async Task<VPCP.Core.Entities.Legacy.McDuan?> FindWithScopeAsync(int id)
    {
        var entity = await _context.McDuans.FindAsync(id);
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

