using VPCP.Core.Constants;
using VPCP.Core.Entities.Legacy;
using VPCP.Core.Interfaces;
using VPCP.Infrastructure.Authorization;
using VPCP.Infrastructure.Data;
using VPCP.Web.Models;
using VPCP.Web.Resources;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

namespace VPCP.Web.Controllers;

[Authorize]
[HasPermission(PermissionCodes.DatHangView)]
public class DatHangController : Controller
{
    private readonly AppDbContext _context;
    private readonly IAuditService _auditService;
    private readonly ITenantContext _tenantContext;
    private readonly IStringLocalizer<SharedResources> _localizer;

    public DatHangController(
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

    public async Task<IActionResult> Index(
        string? timeFilter = null,
        DateTime? fromDate = null, DateTime? toDate = null,
        string? searchKH = null, string? searchDA = null)
    {
        var (from, to, effectiveFilter) = VPCP.Web.Helpers.DateRangeHelper.Resolve(timeFilter, fromDate, toDate);

        var stationLookup = await GetStationLookupAsync();

        IQueryable<VPCP.Core.Entities.Legacy.McDathang> query = _context.McDathangs.AsNoTracking()
            .Include(d => d.Khachhang)
            .Include(d => d.Duan);

        if (_tenantContext.StationId.HasValue)
        {
            query = query.Where(d => d.MATRAM == _tenantContext.StationId.Value);
        }
        else if (!_tenantContext.IsSuperAdmin)
        {
            var tenantStationIds = stationLookup.Keys.Cast<int?>().ToList();
            query = query.Where(d => d.MATRAM.HasValue && tenantStationIds.Contains(d.MATRAM));
        }

        // Search filters — LIKE + case-insensitive via EF.Functions.Like
        if (!string.IsNullOrWhiteSpace(searchKH))
        {
            var pattern = $"%{searchKH.Trim()}%";
            query = query.Where(d => d.Khachhang != null && d.Khachhang.TENKHACHHANG != null
                && EF.Functions.Like(d.Khachhang.TENKHACHHANG, pattern));
        }

        if (!string.IsNullOrWhiteSpace(searchDA))
        {
            var pattern = $"%{searchDA.Trim()}%";
            query = query.Where(d => d.Duan != null && d.Duan.TENDUAN != null
                && EF.Functions.Like(d.Duan.TENDUAN, pattern));
        }

        query = query.Where(d => d.NGAYDATHANG >= from && d.NGAYDATHANG <= to);

        // McMacbetong lookup — all stations or specific station
        var macBeTongQuery = _context.McMacbetongs.AsNoTracking();
        if (_tenantContext.StationId.HasValue)
            macBeTongQuery = macBeTongQuery.Where(m => m.MATRAM == _tenantContext.StationId.Value);
        var macBeTongLookup = await macBeTongQuery
            .ToDictionaryAsync(m => m.MAMACBETONG, m => m.TENMACBETONG);

        var entities = await query
            .OrderByDescending(d => d.NGAYDATHANG)
            .ToListAsync();

        var items = entities.Select(d => new DatHangViewModel
        {
            MADATHANG = d.MADATHANG,
            MADH = d.MADH,
            MAKH = d.MAKH,
            TenKhachHang = d.Khachhang?.TENKHACHHANG,
            MADUAN = d.MADUAN,
            TenDuAn = d.Duan?.TENDUAN,
            MAMACBETONG = d.MAMACBETONG,
            TenMacBeTong = d.MAMACBETONG.HasValue
                ? macBeTongLookup.GetValueOrDefault(d.MAMACBETONG.Value)
                : null,
            METKHOIDATHANG = d.METKHOIDATHANG,
            NGAYDATHANG = d.NGAYDATHANG,
            TONGSOPHIEU = d.TONGSOPHIEU,
            METKHOITICHLUY = d.METKHOITICHLUY,
            TienDoPercent = (d.METKHOIDATHANG.HasValue && d.METKHOIDATHANG.Value != 0f)
                ? (decimal?)Math.Round(
                    (decimal)(d.METKHOITICHLUY ?? 0f) / (decimal)d.METKHOIDATHANG.Value * 100m,
                    1)
                : null,
            HOATDONG = d.HOATDONG,
            MATRAM = d.MATRAM
        }).ToList();

        foreach (var item in items)
            item.TenTram = item.MATRAM.HasValue && stationLookup.TryGetValue(item.MATRAM.Value, out var name) ? name : null;

        ViewBag.TimeFilter = effectiveFilter;
        ViewBag.FilterFrom = from;
        ViewBag.FilterTo = to;
        ViewBag.CanEdit = _tenantContext.CanEditDanhMuc;
        return View(items);
    }

    [HasPermission(PermissionCodes.DatHangCreate)]
    public async Task<IActionResult> Create()
    {
        var syncGuard = SyncModeGuard(); if (syncGuard != null) return syncGuard;
        if (!_tenantContext.StationId.HasValue)
        {
            TempData["Warning"] = _localizer["DatHang_SelectStation"].Value;
            return RedirectToAction(nameof(Index));
        }

        var stationId = _tenantContext.StationId.Value;
        await PopulateDropdownsAsync(stationId);

        return View(new DatHangFormViewModel
        {
            MATRAM = stationId,
            NGAYDATHANG = DateTime.Today,
            HOATDONG = true
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [HasPermission(PermissionCodes.DatHangCreate)]
    public async Task<IActionResult> Create(DatHangFormViewModel model)
    {
        var syncGuard = SyncModeGuard(); if (syncGuard != null) return syncGuard;
        if (!model.MATRAM.HasValue)
        {
            TempData["Warning"] = _localizer["DatHang_SelectStation"].Value;
            return RedirectToAction(nameof(Index));
        }

        if (!ModelState.IsValid)
        {
            await PopulateDropdownsAsync(model.MATRAM.Value);
            return View(model);
        }

        var entity = new McDathang
        {
            MAKH = model.MAKH,
            MADUAN = model.MADUAN,
            MAMACBETONG = model.MAMACBETONG,
            METKHOIDATHANG = model.METKHOIDATHANG,
            NGAYDATHANG = model.NGAYDATHANG,
            TONGSOPHIEU = model.TONGSOPHIEU,
            METKHOITICHLUY = model.METKHOITICHLUY,
            MADH = model.MADH,
            MATRAM = model.MATRAM,
            HOATDONG = model.HOATDONG,
            ISSYNC = null,
            SYSCCHENGE = null
        };

        _context.McDathangs.Add(entity);
        await _context.SaveChangesAsync();

        await _auditService.LogAsync(AuditActions.CreateDatHang, "McDathang",
            entity.MADATHANG.ToString(),
            newValues: new { entity.MAKH, entity.MADUAN, entity.MAMACBETONG, entity.MATRAM });

        TempData["Success"] = _localizer["DatHang_Created"].Value;
        return RedirectToAction(nameof(Index));
    }

    [HasPermission(PermissionCodes.DatHangEdit)]
    public async Task<IActionResult> Edit(int id)
    {
        var syncGuard = SyncModeGuard(); if (syncGuard != null) return syncGuard;
        var entity = await FindWithScopeAsync(id);
        if (entity == null) return NotFound();

        var stationName = entity.MATRAM.HasValue
            ? await _context.McTramtrons.Where(s => s.MATRAM == entity.MATRAM.Value).Select(s => s.TENTRAM).FirstOrDefaultAsync()
            : null;

        if (entity.MATRAM.HasValue)
            await PopulateDropdownsAsync(entity.MATRAM.Value);

        return View("Create", new DatHangFormViewModel
        {
            MADATHANG = entity.MADATHANG,
            MADH = entity.MADH,
            MAKH = entity.MAKH,
            MADUAN = entity.MADUAN,
            MAMACBETONG = entity.MAMACBETONG,
            METKHOIDATHANG = entity.METKHOIDATHANG,
            NGAYDATHANG = entity.NGAYDATHANG,
            TONGSOPHIEU = entity.TONGSOPHIEU,
            METKHOITICHLUY = entity.METKHOITICHLUY,
            HOATDONG = entity.HOATDONG ?? true,
            MATRAM = entity.MATRAM,
            TenTram = stationName
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [HasPermission(PermissionCodes.DatHangEdit)]
    public async Task<IActionResult> Edit(DatHangFormViewModel model)
    {
        var syncGuard = SyncModeGuard(); if (syncGuard != null) return syncGuard;
        if (!ModelState.IsValid)
        {
            if (model.MATRAM.HasValue)
                await PopulateDropdownsAsync(model.MATRAM.Value);
            return View("Create", model);
        }

        var entity = await FindWithScopeAsync(model.MADATHANG);
        if (entity == null) return NotFound();

        entity.MAKH = model.MAKH;
        entity.MADUAN = model.MADUAN;
        entity.MAMACBETONG = model.MAMACBETONG;
        entity.METKHOIDATHANG = model.METKHOIDATHANG;
        entity.NGAYDATHANG = model.NGAYDATHANG;
        entity.TONGSOPHIEU = model.TONGSOPHIEU;
        entity.METKHOITICHLUY = model.METKHOITICHLUY;
        entity.MADH = model.MADH;
        entity.HOATDONG = model.HOATDONG;
        entity.ISSYNC = null;
        entity.SYSCCHENGE = null;

        await _context.SaveChangesAsync();

        await _auditService.LogAsync(AuditActions.UpdateDatHang, "McDathang",
            entity.MADATHANG.ToString());

        TempData["Success"] = _localizer["DatHang_Updated"].Value;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [HasPermission(PermissionCodes.DatHangDelete)]
    public async Task<IActionResult> Delete(int id)
    {
        var syncGuard = SyncModeGuard(); if (syncGuard != null) return syncGuard;
        var entity = await FindWithScopeAsync(id);
        if (entity == null) return NotFound();

        _context.McDathangs.Remove(entity);
        await _context.SaveChangesAsync();

        await _auditService.LogAsync(AuditActions.DeleteDatHang, "McDathang", id.ToString());

        TempData["Success"] = _localizer["DatHang_Deleted"].Value;
        return RedirectToAction(nameof(Index));
    }

    // ── Helpers ──

    /// <summary>
    /// Find entity with tenant scope. McDathang has no MACHUTRAM — scope via station membership.
    /// </summary>
    private async Task<McDathang?> FindWithScopeAsync(int id)
    {
        var entity = await _context.McDathangs.FindAsync(id);
        if (entity == null) return null;

        if (!_tenantContext.IsSuperAdmin)
        {
            var tenantStationIds = await _context.McTramtrons
                .Where(s => s.MACHUTRAM == _tenantContext.TenantId)
                .Select(s => s.MATRAM)
                .ToListAsync();

            if (entity.MATRAM == null || !tenantStationIds.Contains(entity.MATRAM.Value))
                return null;
        }

        return entity;
    }

    /// <summary>
    /// Populate 3 dropdown SelectLists (Khách hàng, Dự án, Cấp phối) filtered by station.
    /// </summary>
    private async Task PopulateDropdownsAsync(int stationId)
    {
        // Khách hàng — McKhachhang has MACHUTRAM for tenant + MATRAM for station
        var khachHangQuery = _context.McKhachhangs.AsNoTracking();
        if (!_tenantContext.IsSuperAdmin)
            khachHangQuery = khachHangQuery.Where(k => k.MACHUTRAM == _tenantContext.TenantId);

        var khachHangs = await khachHangQuery
            .OrderBy(k => k.TENKHACHHANG)
            .Select(k => new { k.MAKH, k.TENKHACHHANG })
            .ToListAsync();

        ViewBag.KhachHangs = new SelectList(khachHangs, "MAKH", "TENKHACHHANG");

        // Dự án — filtered by station
        var duAns = await _context.McDuans.AsNoTracking()
            .Where(d => d.MATRAM == stationId)
            .OrderBy(d => d.TENDUAN)
            .Select(d => new { d.MADUAN, d.TENDUAN })
            .ToListAsync();

        ViewBag.DuAns = new SelectList(duAns, "MADUAN", "TENDUAN");

        // Cấp phối — filtered by station (no nav property on McDathang)
        var macBeTongs = await _context.McMacbetongs.AsNoTracking()
            .Where(m => m.MATRAM == stationId)
            .OrderBy(m => m.TENMACBETONG)
            .Select(m => new { m.MAMACBETONG, m.TENMACBETONG })
            .ToListAsync();

        ViewBag.MacBeTongs = new SelectList(macBeTongs, "MAMACBETONG", "TENMACBETONG");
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

