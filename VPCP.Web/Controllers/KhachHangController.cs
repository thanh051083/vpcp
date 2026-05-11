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
public class KhachHangController : Controller
{
    private readonly AppDbContext _context;
    private readonly IAuditService _auditService;
    private readonly ITenantContext _tenantContext;
    private readonly IStringLocalizer<SharedResources> _localizer;

    public KhachHangController(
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
        var query = _context.McKhachhangs.AsNoTracking();

        // Tenant scoping
        if (!_tenantContext.IsSuperAdmin)
            query = query.Where(kh => kh.MACHUTRAM == _tenantContext.TenantId);

        // Station filter from sidebar (null = all stations)
        if (_tenantContext.StationId.HasValue)
            query = query.Where(kh => kh.MATRAM == _tenantContext.StationId.Value);

        var stationLookup = await GetStationLookupAsync();

        var items = await query
            .OrderBy(kh => kh.TENKHACHHANG)
            .Select(kh => new KhachHangViewModel
            {
                MAKH = kh.MAKH,
                TENKHACHHANG = kh.TENKHACHHANG ?? "",
                MAKHACHHANG = kh.MAKHACHHANG,
                DIACHI = kh.DIACHI,
                MATRAM = kh.MATRAM,
                MACHUTRAM = kh.MACHUTRAM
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
            TempData["Warning"] = _localizer["KhachHang_SelectStation"].Value;
            return RedirectToAction(nameof(Index));
        }
        return View(new KhachHangViewModel { MATRAM = _tenantContext.StationId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [HasPermission(PermissionCodes.DanhMucCreate)]
    public async Task<IActionResult> Create(KhachHangViewModel model)
    {
        var syncGuard = SyncModeGuard(); if (syncGuard != null) return syncGuard;
        if (!ModelState.IsValid)
            return View(model);

        // Trim string fields
        model.TENKHACHHANG = model.TENKHACHHANG.Trim();
        model.DIACHI = model.DIACHI?.Trim();

        // Duplicate check: same TENKHACHHANG in same MATRAM
        var nameUpper = model.TENKHACHHANG.ToUpper();
        var duplicateExists = await _context.McKhachhangs.AnyAsync(x =>
            x.MATRAM == model.MATRAM &&
            x.TENKHACHHANG != null &&
            x.TENKHACHHANG.Trim().ToUpper() == nameUpper);
        if (duplicateExists)
        {
            ModelState.AddModelError("TENKHACHHANG", "Tên khách hàng đã tồn tại trong trạm này.");
            return View(model);
        }

        // Auto-code: next sequential MAKHACHHANG within station
        var maxCode = await _context.McKhachhangs
            .Where(x => x.MATRAM == model.MATRAM)
            .MaxAsync(x => (int?)x.MAKHACHHANG) ?? 0;

        var entity = new VPCP.Core.Entities.Legacy.McKhachhang
        {
            TENKHACHHANG = model.TENKHACHHANG,
            DIACHI = model.DIACHI,
            MAKHACHHANG = maxCode + 1,
            MATRAM = model.MATRAM,
            MACHUTRAM = _tenantContext.TenantId ?? 0,
            ISSYNC = null,
            SYSCCHENGE = null
        };

        _context.McKhachhangs.Add(entity);
        await _context.SaveChangesAsync();

        await _auditService.LogAsync(AuditActions.CreateKhachHang, "McKhachhang", entity.MAKH.ToString(),
            newValues: new { entity.TENKHACHHANG, entity.MAKHACHHANG, entity.MATRAM });

        TempData["Success"] = _localizer["KhachHang_Created", model.TENKHACHHANG].Value;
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

        return View("Create", new KhachHangViewModel
        {
            MAKH = entity.MAKH,
            TENKHACHHANG = entity.TENKHACHHANG ?? "",
            DIACHI = entity.DIACHI,
            MAKHACHHANG = entity.MAKHACHHANG,
            MATRAM = entity.MATRAM,
            MACHUTRAM = entity.MACHUTRAM,
            TenTram = stationName
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [HasPermission(PermissionCodes.DanhMucEdit)]
    public async Task<IActionResult> Edit(KhachHangViewModel model)
    {
        var syncGuard = SyncModeGuard(); if (syncGuard != null) return syncGuard;
        if (!ModelState.IsValid)
            return View("Create", model);

        // Trim string fields
        model.TENKHACHHANG = model.TENKHACHHANG.Trim();
        model.DIACHI = model.DIACHI?.Trim();

        // Duplicate check: same TENKHACHHANG in same MATRAM, excluding self
        var nameUpper = model.TENKHACHHANG.ToUpper();
        var duplicateExists = await _context.McKhachhangs.AnyAsync(x =>
            x.MAKH != model.MAKH &&
            x.MATRAM == model.MATRAM &&
            x.TENKHACHHANG != null &&
            x.TENKHACHHANG.Trim().ToUpper() == nameUpper);
        if (duplicateExists)
        {
            ModelState.AddModelError("TENKHACHHANG", "Tên khách hàng đã tồn tại trong trạm này.");
            return View("Create", model);
        }

        var entity = await FindWithScopeAsync(model.MAKH);
        if (entity == null) return NotFound();

        entity.TENKHACHHANG = model.TENKHACHHANG;
        entity.DIACHI = model.DIACHI;
        // Keep existing MAKHACHHANG and MATRAM — do NOT overwrite
        entity.ISSYNC = null;
        entity.SYSCCHENGE = null;

        await _context.SaveChangesAsync();

        await _auditService.LogAsync(AuditActions.UpdateKhachHang, "McKhachhang", entity.MAKH.ToString());

        TempData["Success"] = _localizer["KhachHang_Updated", model.TENKHACHHANG].Value;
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

        _context.McKhachhangs.Remove(entity);
        await _context.SaveChangesAsync();

        await _auditService.LogAsync(AuditActions.DeleteKhachHang, "McKhachhang", id.ToString());

        TempData["Success"] = _localizer["KhachHang_Deleted"].Value;
        return RedirectToAction(nameof(Index));
    }

    // ── Helpers ──

    /// <summary>
    /// Find entity with tenant scope validation.
    /// TenantAdmin can only access entities within their tenant.
    /// </summary>
    private async Task<VPCP.Core.Entities.Legacy.McKhachhang?> FindWithScopeAsync(int id)
    {
        var entity = await _context.McKhachhangs.FindAsync(id);
        if (entity == null) return null;

        // Tenant scope check: non-SuperAdmin can only access own tenant's data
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

