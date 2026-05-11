using VPCP.Core.Constants;
using VPCP.Core.Entities.Legacy;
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
[HasPermission(PermissionCodes.MacBeTongView)]
public class MacBeTongController : Controller
{
    private readonly AppDbContext _context;
    private readonly IAuditService _auditService;
    private readonly ITenantContext _tenantContext;
    private readonly IStringLocalizer<SharedResources> _localizer;

    public MacBeTongController(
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
        var stationLookup = await GetStationLookupAsync();
        var gates = new List<MacBeTongFormViewModel.GateInfo>();

        IQueryable<VPCP.Core.Entities.Legacy.McMacbetong> query;

        if (_tenantContext.StationId.HasValue)
        {
            var stationId = _tenantContext.StationId.Value;

            // Load gates for current station (dynamic columns)
            gates = await _context.McCuavls.AsNoTracking()
                .Where(c => c.MATRAM == stationId)
                .OrderBy(c => c.STTCUAVL)
                .Select(c => new MacBeTongFormViewModel.GateInfo
                {
                    MACUAVL = c.MACUAVL,
                    TENCUAVL = c.TENCUAVL,
                    DONVITINH = c.DONVITINH
                })
                .ToListAsync();

            query = _context.McMacbetongs.AsNoTracking()
                .Where(m => m.MATRAM == stationId);
        }
        else
        {
            // All stations — no gate columns, tenant scoping
            query = _context.McMacbetongs.AsNoTracking();
            if (!_tenantContext.IsSuperAdmin)
            {
                var tenantStationIds = stationLookup.Keys.ToList();
                query = query.Where(m => tenantStationIds.Contains(m.MATRAM));
            }
        }

        query = query.Include(m => m.SoluongvlList);

        ViewBag.Gates = gates;

        var entities = await query
            .OrderBy(m => m.TENMACBETONG)
            .ToListAsync();

        var items = entities.Select(m => new MacBeTongViewModel
        {
            MAMACBETONG = m.MAMACBETONG,
            MAMACBT = m.MAMACBT,
            TENMACBETONG = m.TENMACBETONG,
            CUONGDO = m.CUONGDO,
            COTLIEUMAX = m.COTLIEUMAX,
            DOSUT = m.DOSUT,
            DONGIA = m.DONGIA,
            MATRAM = m.MATRAM,
            Quantities = m.SoluongvlList?.ToDictionary(s => s.MACUAVL, s => s.SOLUONG) ?? new(),
            // UX-02 D-05: face-value sum across all bins regardless of DONVITINH (1 L nước ≈ 1 kg convention);
            // NULL when the recipe has zero McSoluongvl rows so the view renders em-dash (D-07).
            TongKhoiLuong = m.SoluongvlList != null && m.SoluongvlList.Any()
                ? (double?)m.SoluongvlList.Sum(s => s.SOLUONG ?? 0f)
                : null
        }).ToList();

        foreach (var item in items)
            item.TenTram = stationLookup.TryGetValue(item.MATRAM, out var name) ? name : null;

        ViewBag.CanEdit = _tenantContext.CanEditCapPhoi;
        return View(items);
    }

    [HasPermission(PermissionCodes.MacBeTongCreate)]
    public async Task<IActionResult> Create()
    {
        var syncGuard = SyncModeGuard(); if (syncGuard != null) return syncGuard;
        if (!_tenantContext.StationId.HasValue)
        {
            TempData["Warning"] = _localizer["MacBeTong_SelectStation"].Value;
            return RedirectToAction(nameof(Index));
        }

        var model = new MacBeTongFormViewModel
        {
            MATRAM = _tenantContext.StationId.Value,
            Gates = await LoadGatesAsync(_tenantContext.StationId.Value)
        };

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [HasPermission(PermissionCodes.MacBeTongCreate)]
    public async Task<IActionResult> Create(MacBeTongFormViewModel model)
    {
        var syncGuard = SyncModeGuard(); if (syncGuard != null) return syncGuard;
        if (!ModelState.IsValid)
        {
            model.Gates = await LoadGatesAsync(model.MATRAM);
            return View(model);
        }

        // Build gate lookup for TENCUAVL denormalization
        var gateLookup = await _context.McCuavls.AsNoTracking()
            .Where(c => c.MATRAM == model.MATRAM)
            .ToDictionaryAsync(c => c.MACUAVL, c => c.TENCUAVL);

        var entity = new McMacbetong
        {
            MATRAM = model.MATRAM,
            TENMACBETONG = model.TENMACBETONG,
            CUONGDO = model.CUONGDO,
            COTLIEUMAX = model.COTLIEUMAX,
            DOSUT = model.DOSUT,
            DONGIA = model.DONGIA,
            MAMACBT = model.MAMACBT,
            ISSYNC = null,
            SYSCCHENGE = null
        };

        _context.McMacbetongs.Add(entity);
        await _context.SaveChangesAsync(); // generates MAMACBETONG

        // Create McSoluongvl rows for each gate
        var soluongRows = BuildSoluongvlRows(entity.MAMACBETONG, model.Quantities, gateLookup);
        if (soluongRows.Count > 0)
        {
            _context.McSoluongvls.AddRange(soluongRows);
            await _context.SaveChangesAsync();
        }

        await _auditService.LogAsync(AuditActions.CreateMacBeTong, "McMacbetong",
            entity.MAMACBETONG.ToString(),
            newValues: new { entity.TENMACBETONG, entity.MATRAM, Quantities = soluongRows.Count });

        TempData["Success"] = _localizer["MacBeTong_Created", model.TENMACBETONG].Value;
        return RedirectToAction(nameof(Index));
    }

    [HasPermission(PermissionCodes.MacBeTongEdit)]
    public async Task<IActionResult> Edit(int id)
    {
        var syncGuard = SyncModeGuard(); if (syncGuard != null) return syncGuard;
        var entity = await FindWithScopeAsync(id);
        if (entity == null) return NotFound();

        var stationName = await _context.McTramtrons.Where(s => s.MATRAM == entity.MATRAM).Select(s => s.TENTRAM).FirstOrDefaultAsync();

        var gates = await LoadGatesAsync(entity.MATRAM);

        // Load existing quantities
        var existingQty = await _context.McSoluongvls.AsNoTracking()
            .Where(s => s.MAMACBETONG == id)
            .ToDictionaryAsync(s => s.MACUAVL, s => s.SOLUONG);

        var model = new MacBeTongFormViewModel
        {
            MAMACBETONG = entity.MAMACBETONG,
            MAMACBT = entity.MAMACBT,
            TENMACBETONG = entity.TENMACBETONG ?? "",
            CUONGDO = entity.CUONGDO,
            COTLIEUMAX = entity.COTLIEUMAX,
            DOSUT = entity.DOSUT,
            DONGIA = entity.DONGIA,
            MATRAM = entity.MATRAM,
            TenTram = stationName,
            Gates = gates,
            Quantities = existingQty
        };

        return View("Create", model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [HasPermission(PermissionCodes.MacBeTongEdit)]
    public async Task<IActionResult> Edit(MacBeTongFormViewModel model)
    {
        var syncGuard = SyncModeGuard(); if (syncGuard != null) return syncGuard;
        if (!ModelState.IsValid)
        {
            model.Gates = await LoadGatesAsync(model.MATRAM);
            return View("Create", model);
        }

        var entity = await FindWithScopeAsync(model.MAMACBETONG);
        if (entity == null) return NotFound();

        // Build gate lookup for TENCUAVL denormalization
        var gateLookup = await _context.McCuavls.AsNoTracking()
            .Where(c => c.MATRAM == entity.MATRAM)
            .ToDictionaryAsync(c => c.MACUAVL, c => c.TENCUAVL);

        // Update scalar fields
        entity.TENMACBETONG = model.TENMACBETONG;
        entity.CUONGDO = model.CUONGDO;
        entity.COTLIEUMAX = model.COTLIEUMAX;
        entity.DOSUT = model.DOSUT;
        entity.DONGIA = model.DONGIA;
        entity.MAMACBT = model.MAMACBT;
        entity.ISSYNC = null;
        entity.SYSCCHENGE = null;

        // Replace McSoluongvl: remove all, add new
        var existingRows = await _context.McSoluongvls
            .Where(s => s.MAMACBETONG == entity.MAMACBETONG)
            .ToListAsync();
        _context.McSoluongvls.RemoveRange(existingRows);

        var newRows = BuildSoluongvlRows(entity.MAMACBETONG, model.Quantities, gateLookup);
        if (newRows.Count > 0)
            _context.McSoluongvls.AddRange(newRows);

        await _context.SaveChangesAsync();

        await _auditService.LogAsync(AuditActions.UpdateMacBeTong, "McMacbetong",
            entity.MAMACBETONG.ToString());

        TempData["Success"] = _localizer["MacBeTong_Updated", model.TENMACBETONG].Value;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [HasPermission(PermissionCodes.MacBeTongDelete)]
    public async Task<IActionResult> Delete(int id)
    {
        var syncGuard = SyncModeGuard(); if (syncGuard != null) return syncGuard;
        var entity = await FindWithScopeAsync(id);
        if (entity == null) return NotFound();

        // Remove children first to avoid FK violation (Restrict)
        var childRows = await _context.McSoluongvls
            .Where(s => s.MAMACBETONG == id)
            .ToListAsync();
        _context.McSoluongvls.RemoveRange(childRows);

        _context.McMacbetongs.Remove(entity);
        await _context.SaveChangesAsync();

        await _auditService.LogAsync(AuditActions.DeleteMacBeTong, "McMacbetong", id.ToString());

        TempData["Success"] = _localizer["MacBeTong_Deleted"].Value;
        return RedirectToAction(nameof(Index));
    }

    // ── Helpers ──

    /// <summary>
    /// Find entity with tenant scope. McMacbetong has no MACHUTRAM — scope via station membership.
    /// </summary>
    private async Task<McMacbetong?> FindWithScopeAsync(int id)
    {
        var entity = await _context.McMacbetongs.FindAsync(id);
        if (entity == null) return null;

        if (!_tenantContext.IsSuperAdmin)
        {
            var tenantStationIds = await _context.McTramtrons
                .Where(s => s.MACHUTRAM == _tenantContext.TenantId)
                .Select(s => s.MATRAM)
                .ToListAsync();

            if (!tenantStationIds.Contains(entity.MATRAM))
                return null;
        }

        return entity;
    }

    /// <summary>
    /// Load gate list for a station, ordered by display order.
    /// </summary>
    private async Task<List<MacBeTongFormViewModel.GateInfo>> LoadGatesAsync(int stationId)
    {
        return await _context.McCuavls.AsNoTracking()
            .Where(c => c.MATRAM == stationId)
            .OrderBy(c => c.STTCUAVL)
            .Select(c => new MacBeTongFormViewModel.GateInfo
            {
                MACUAVL = c.MACUAVL,
                TENCUAVL = c.TENCUAVL,
                DONVITINH = c.DONVITINH
            })
            .ToListAsync();
    }

    /// <summary>
    /// Build McSoluongvl rows from the form Quantities dict, skipping null/zero values.
    /// Denormalizes TENCUAVL from the gate lookup.
    /// </summary>
    private static List<McSoluongvl> BuildSoluongvlRows(
        int mamacbetong,
        Dictionary<int, float?> quantities,
        Dictionary<int, string?> gateLookup)
    {
        var rows = new List<McSoluongvl>();
        foreach (var (macuavl, soluong) in quantities)
        {
            if (!soluong.HasValue) continue;

            rows.Add(new McSoluongvl
            {
                MAMACBETONG = mamacbetong,
                MACUAVL = macuavl,
                SOLUONG = soluong.Value,
                TENCUAVL = gateLookup.GetValueOrDefault(macuavl),
                MALOAIPG = null
            });
        }
        return rows;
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
    /// Original WinForms logic: kieudongboMac == 1 → disable CUD buttons.
    /// </summary>
    private IActionResult? SyncModeGuard()
    {
        if (!_tenantContext.IsSuperAdmin && !_tenantContext.CanEditCapPhoi)
        {
            TempData["Error"] = _localizer["Shared_SyncModeRestriction"].Value;
            return RedirectToAction(nameof(Index));
        }
        return null;
    }
}

