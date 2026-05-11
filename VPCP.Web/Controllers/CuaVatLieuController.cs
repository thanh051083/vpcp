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
[HasPermission(PermissionCodes.CaiDatView)]
public class CuaVatLieuController : Controller
{
    private readonly AppDbContext _context;
    private readonly IAuditService _auditService;
    private readonly ITenantContext _tenantContext;
    private readonly IStringLocalizer<SharedResources> _localizer;

    public CuaVatLieuController(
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
        // Station required — K011
        if (!_tenantContext.StationId.HasValue)
        {
            ViewBag.StationRequired = true;
            return View(new List<CuaVatLieuViewModel>());
        }

        var stationId = _tenantContext.StationId.Value;
        ViewBag.SelectedStationId = stationId;

        // Tenant scoping — K007 pattern (b): verify station belongs to tenant
        if (!_tenantContext.IsSuperAdmin)
        {
            var stationBelongsToTenant = await _context.McTramtrons.AsNoTracking()
                .AnyAsync(s => s.MATRAM == stationId && s.MACHUTRAM == _tenantContext.TenantId);
            if (!stationBelongsToTenant)
            {
                ViewBag.StationRequired = true;
                return View(new List<CuaVatLieuViewModel>());
            }
        }

        var items = await _context.McCuavls.AsNoTracking()
            .Include(c => c.Loaivl)
            .Where(c => c.MATRAM == stationId)
            .OrderBy(c => c.STTCUAVL)
            .Select(c => new CuaVatLieuViewModel
            {
                MACUAVL = c.MACUAVL,
                STTCUAVL = c.STTCUAVL,
                MATRAM = c.MATRAM,
                MALOAIVL = c.MALOAIVL,
                TENCUAVL = c.TENCUAVL ?? "",
                HESOCHUYEN = c.HESOCHUYEN,
                DONVITINH = c.DONVITINH,
                TenLoaiVL = c.Loaivl != null ? c.Loaivl.TENLOAIVL : null
            })
            .ToListAsync();

        ViewBag.HasGates = items.Any();

        return View(items);
    }

    [HasPermission(PermissionCodes.CaiDatCreate)]
    public async Task<IActionResult> Create(int? stationId)
    {
        var sid = stationId ?? _tenantContext.StationId;
        if (!sid.HasValue)
        {
            TempData["Warning"] = _localizer["CuaVatLieu_SelectStation"].Value;
            return RedirectToAction(nameof(Index));
        }

        // Verify station belongs to tenant
        if (!await IsStationInTenantAsync(sid.Value))
            return NotFound();

        await PopulateDropdowns(sid.Value);

        return View(new CuaVatLieuViewModel { MATRAM = sid.Value, DONVITINH = "kg" });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [HasPermission(PermissionCodes.CaiDatCreate)]
    public async Task<IActionResult> Create(CuaVatLieuViewModel model)
    {
        if (!ModelState.IsValid)
        {
            await PopulateDropdowns(model.MATRAM);
            return View(model);
        }

        // Verify station belongs to tenant
        if (!await IsStationInTenantAsync(model.MATRAM))
            return NotFound();

        model.TENCUAVL = model.TENCUAVL.Trim();

        // Duplicate check: same TENCUAVL in same MATRAM (case-insensitive)
        var nameUpper = model.TENCUAVL.ToUpper();
        var exists = await _context.McCuavls.AnyAsync(c =>
            c.MATRAM == model.MATRAM &&
            c.TENCUAVL != null &&
            c.TENCUAVL.Trim().ToUpper() == nameUpper);
        if (exists)
        {
            ModelState.AddModelError("TENCUAVL", "Tên cửa này đã tồn tại trong trạm.");
            await PopulateDropdowns(model.MATRAM);
            return View(model);
        }

        // Auto-assign STTCUAVL = max + 1 within station
        var maxStt = await _context.McCuavls
            .Where(c => c.MATRAM == model.MATRAM)
            .MaxAsync(c => (int?)c.STTCUAVL) ?? 0;

        var entity = new McCuavl
        {
            STTCUAVL = maxStt + 1,
            MATRAM = model.MATRAM,
            MALOAIVL = model.MALOAIVL,
            TENCUAVL = model.TENCUAVL,
            HESOCHUYEN = model.HESOCHUYEN,
            DONVITINH = model.DONVITINH?.Trim()
        };

        _context.McCuavls.Add(entity);
        await _context.SaveChangesAsync();

        await _auditService.LogAsync(AuditActions.CreateCuaVatLieu, "McCuavl",
            entity.MACUAVL.ToString(),
            newValues: new { entity.TENCUAVL, entity.MATRAM, entity.STTCUAVL });

        TempData["Success"] = _localizer["CuaVatLieu_Created", model.TENCUAVL].Value;
        return RedirectToAction(nameof(Index));
    }

    [HasPermission(PermissionCodes.CaiDatEdit)]
    public async Task<IActionResult> Edit(int id)
    {
        var entity = await FindWithScopeAsync(id);
        if (entity == null) return NotFound();

        await PopulateDropdowns(entity.MATRAM);

        return View("Create", new CuaVatLieuViewModel
        {
            MACUAVL = entity.MACUAVL,
            STTCUAVL = entity.STTCUAVL,
            MATRAM = entity.MATRAM,
            MALOAIVL = entity.MALOAIVL,
            TENCUAVL = entity.TENCUAVL ?? "",
            HESOCHUYEN = entity.HESOCHUYEN,
            DONVITINH = entity.DONVITINH ?? "kg"
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [HasPermission(PermissionCodes.CaiDatEdit)]
    public async Task<IActionResult> Edit(CuaVatLieuViewModel model)
    {
        if (!ModelState.IsValid)
        {
            await PopulateDropdowns(model.MATRAM);
            return View("Create", model);
        }

        var entity = await FindWithScopeAsync(model.MACUAVL);
        if (entity == null) return NotFound();

        model.TENCUAVL = model.TENCUAVL.Trim();

        // Duplicate check excluding self
        var nameUpper = model.TENCUAVL.ToUpper();
        var exists = await _context.McCuavls.AnyAsync(c =>
            c.MACUAVL != model.MACUAVL &&
            c.MATRAM == entity.MATRAM &&
            c.TENCUAVL != null &&
            c.TENCUAVL.Trim().ToUpper() == nameUpper);
        if (exists)
        {
            ModelState.AddModelError("TENCUAVL", "Tên cửa này đã tồn tại trong trạm.");
            await PopulateDropdowns(entity.MATRAM);
            return View("Create", model);
        }

        entity.TENCUAVL = model.TENCUAVL;
        entity.MALOAIVL = model.MALOAIVL;
        entity.HESOCHUYEN = model.HESOCHUYEN;
        entity.DONVITINH = model.DONVITINH?.Trim();
        entity.STTCUAVL = model.STTCUAVL;
        // McCuavl has no ISSYNC/SYSCCHENGE — do NOT null sync fields

        await _context.SaveChangesAsync();

        await _auditService.LogAsync(AuditActions.UpdateCuaVatLieu, "McCuavl",
            entity.MACUAVL.ToString());

        TempData["Success"] = _localizer["CuaVatLieu_Updated", model.TENCUAVL].Value;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [HasPermission(PermissionCodes.CaiDatDelete)]
    public async Task<IActionResult> Delete(int id)
    {
        var entity = await FindWithScopeAsync(id);
        if (entity == null) return NotFound();

        // Guard: cannot delete if referenced by McSoluongvl
        var hasChildren = await _context.McSoluongvls.AnyAsync(s => s.MACUAVL == id);
        if (hasChildren)
        {
            TempData["Error"] = _localizer["CuaVatLieu_InUseCannotDelete"].Value;
            return RedirectToAction(nameof(Index));
        }

        _context.McCuavls.Remove(entity);
        await _context.SaveChangesAsync();

        await _auditService.LogAsync(AuditActions.DeleteCuaVatLieu, "McCuavl", id.ToString());

        TempData["Success"] = _localizer["CuaVatLieu_Deleted"].Value;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [HasPermission(PermissionCodes.CaiDatCreate)]
    public async Task<IActionResult> Init(int stationId)
    {
        // Validate station belongs to tenant
        if (!await IsStationInTenantAsync(stationId))
            return NotFound();

        // Idempotency check: only create when station has zero gates
        var hasGates = await _context.McCuavls.AnyAsync(c => c.MATRAM == stationId);
        if (hasGates)
        {
            TempData["Error"] = _localizer["CuaVatLieu_AlreadyHasBins"].Value;
            return RedirectToAction(nameof(Index));
        }

        // Resolve MALOAIVL by name from McLoaivl
        var loaiVlLookup = await _context.McLoaivls.AsNoTracking()
            .Where(l => l.TENLOAIVL != null)
            .ToDictionaryAsync(l => l.TENLOAIVL!.Trim().ToUpper(), l => l.MALOAIVL);

        // 9 default gates — UX-01 D-03: DONVITINH per-bin ("kg" for bins 1-6 and 8-9; "lít" for bin 7 Nước)
        var defaultGates = new[]
        {
            new { STT = 1, Name = "Cát 1",     LoaiVL = "CÁT",     HeSo = 1513.0, DonVi = "kg" },
            new { STT = 2, Name = "Cát 2",     LoaiVL = "CÁT",     HeSo = 1513.0, DonVi = "kg" },
            new { STT = 3, Name = "Đá 1",      LoaiVL = "ĐÁ",      HeSo = 1417.0, DonVi = "kg" },
            new { STT = 4, Name = "Đá 2",      LoaiVL = "ĐÁ",      HeSo = 1417.0, DonVi = "kg" },
            new { STT = 5, Name = "Xi măng 1", LoaiVL = "XI MĂNG", HeSo = 1.0,    DonVi = "kg" },
            new { STT = 6, Name = "Xi măng 2", LoaiVL = "XI MĂNG", HeSo = 1.0,    DonVi = "kg" },
            new { STT = 7, Name = "Nước",      LoaiVL = "NƯỚC",    HeSo = 1.0,    DonVi = "lít" },
            new { STT = 8, Name = "Phụ gia 1", LoaiVL = "PHỤ GIA", HeSo = 1.0,    DonVi = "kg" },
            new { STT = 9, Name = "Phụ gia 2", LoaiVL = "PHỤ GIA", HeSo = 1.0,    DonVi = "kg" },
        };

        var entities = defaultGates.Select(g => new McCuavl
        {
            STTCUAVL = g.STT,
            MATRAM = stationId,
            MALOAIVL = loaiVlLookup.TryGetValue(g.LoaiVL, out var loaiId) ? loaiId : null,
            TENCUAVL = g.Name,
            HESOCHUYEN = g.HeSo,
            DONVITINH = g.DonVi
        }).ToList();

        _context.McCuavls.AddRange(entities);
        await _context.SaveChangesAsync();

        await _auditService.LogAsync(AuditActions.InitCuaVatLieu, "McCuavl",
            stationId.ToString(),
            newValues: new { StationId = stationId, GateCount = entities.Count });

        TempData["Success"] = _localizer["CuaVatLieu_InitOK"].Value;
        return RedirectToAction(nameof(Index));
    }

    // ── Helpers ──

    /// <summary>
    /// Find entity with tenant scope. McCuavl has no MACHUTRAM — scope via station membership (K007-b).
    /// </summary>
    private async Task<McCuavl?> FindWithScopeAsync(int id)
    {
        var entity = await _context.McCuavls.FindAsync(id);
        if (entity == null) return null;

        if (!_tenantContext.IsSuperAdmin)
        {
            var tenantStationIds = await GetTenantStationIdsAsync();
            if (!tenantStationIds.Contains(entity.MATRAM))
                return null;
        }

        return entity;
    }

    /// <summary>
    /// Returns station IDs belonging to the current tenant.
    /// </summary>
    private async Task<List<int>> GetTenantStationIdsAsync()
    {
        return await _context.McTramtrons
            .Where(s => s.MACHUTRAM == _tenantContext.TenantId)
            .Select(s => s.MATRAM)
            .ToListAsync();
    }

    /// <summary>
    /// Validates that a station belongs to the current tenant (or user is SuperAdmin).
    /// </summary>
    private async Task<bool> IsStationInTenantAsync(int stationId)
    {
        if (_tenantContext.IsSuperAdmin) return true;
        var tenantStationIds = await GetTenantStationIdsAsync();
        return tenantStationIds.Contains(stationId);
    }

    /// <summary>
    /// Populates ViewBag.LoaiVLs with McLoaivl dropdown items.
    /// </summary>
    private async Task PopulateDropdowns(int stationId)
    {
        var loaiVls = await _context.McLoaivls.AsNoTracking()
            .OrderBy(l => l.TENLOAIVL)
            .Select(l => new { l.MALOAIVL, l.TENLOAIVL })
            .ToListAsync();

        ViewBag.LoaiVLs = new SelectList(loaiVls, "MALOAIVL", "TENLOAIVL");
    }
}
