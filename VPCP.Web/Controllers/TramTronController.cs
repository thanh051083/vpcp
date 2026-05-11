using VPCP.Core.Constants;
using VPCP.Core.Interfaces;
using VPCP.Infrastructure.Authorization;
using VPCP.Infrastructure.Data;
using VPCP.Web.Models;
using VPCP.Web.Resources;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Localization;

namespace VPCP.Web.Controllers;

[Authorize]
[HasPermission(PermissionCodes.CaiDatView)]
public class TramTronController : Controller
{
    private readonly AppDbContext _context;
    private readonly IAuditService _auditService;
    private readonly ITenantContext _tenantContext;
    private readonly IMemoryCache _cache;
    private readonly IStringLocalizer<SharedResources> _localizer;

    /// <summary>
    /// Cache key for TramTron list STATUS snapshots (separate from Dashboard's key).
    /// Uses the same heartbeat comparison pattern as the original WinForms app.
    /// </summary>
    private const string TramTronStatusCacheKey = "TramTronStatusSnapshot";

    public TramTronController(
        AppDbContext context,
        IAuditService auditService,
        ITenantContext tenantContext,
        IMemoryCache cache,
        IStringLocalizer<SharedResources> localizer)
    {
        _context = context;
        _auditService = auditService;
        _tenantContext = tenantContext;
        _cache = cache;
        _localizer = localizer;
    }

    public async Task<IActionResult> Index()
    {
        var query = _context.McTramtrons.AsNoTracking();

        if (!_tenantContext.IsSuperAdmin)
            query = query.Where(t => t.MACHUTRAM == _tenantContext.TenantId);

        var items = await query
            .OrderBy(t => t.TENTRAM)
            .Select(t => new TramTronViewModel
            {
                MATRAM = t.MATRAM,
                TENTRAM = t.TENTRAM ?? "",
                DIADIEM = t.DIADIEM,
                SDT = t.SDT,
                CONGSUAT = t.CONGSUAT,
                SOTRAM = t.SOTRAM,
                INPHIEUCP = t.INPHIEUCP ?? false,
                TONTAI = t.TONTAI ?? true,
                MACHUTRAM = t.MACHUTRAM ?? 0,
                STATUS = t.STATUS,
                STATUS_UPDATED_AT = t.STATUS_UPDATED_AT,
            })
            .ToListAsync();

        // Determine connection status: STATUS_UPDATED_AT within 2 minutes → operating
        foreach (var item in items)
        {
            item.IsOperating = item.TONTAI
                && item.STATUS_UPDATED_AT.HasValue
                && (DateTime.Now - item.STATUS_UPDATED_AT.Value).TotalMinutes <= 2;
        }

        return View(items);
    }

    [HasPermission(PermissionCodes.CaiDatCreate)]
    public IActionResult Create()
    {
        return View(new TramTronViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [HasPermission(PermissionCodes.CaiDatCreate)]
    public async Task<IActionResult> Create(TramTronViewModel model)
    {
        if (!ModelState.IsValid)
            return View(model);

        model.TENTRAM = model.TENTRAM.Trim();
        model.DIADIEM = model.DIADIEM?.Trim();
        model.SDT = model.SDT?.Trim();
        model.CONGSUAT = model.CONGSUAT?.Trim();

        // Duplicate check: same TENTRAM (case-insensitive, trimmed) within same MACHUTRAM
        var tenantId = _tenantContext.TenantId ?? 0;
        var nameUpper = model.TENTRAM.ToUpper();
        var duplicateExists = await _context.McTramtrons.AnyAsync(x =>
            x.MACHUTRAM == tenantId &&
            x.TENTRAM != null &&
            x.TENTRAM.Trim().ToUpper() == nameUpper);
        if (duplicateExists)
        {
            ModelState.AddModelError("TENTRAM", "Tên trạm trộn đã tồn tại.");
            return View(model);
        }

        var entity = new VPCP.Core.Entities.Legacy.McTramtron
        {
            TENTRAM = model.TENTRAM,
            DIADIEM = model.DIADIEM,
            SDT = model.SDT,
            CONGSUAT = model.CONGSUAT,
            SOTRAM = model.SOTRAM,
            INPHIEUCP = model.INPHIEUCP,
            TONTAI = model.TONTAI,
            MACHUTRAM = tenantId,
            ISSYNC = null
        };

        _context.McTramtrons.Add(entity);
        await _context.SaveChangesAsync();

        await _auditService.LogAsync(AuditActions.CreateTramTron, "McTramtron", entity.MATRAM.ToString(),
            newValues: new { entity.TENTRAM, entity.SOTRAM, entity.MACHUTRAM });

        TempData["Success"] = _localizer["TramTron_Created", model.TENTRAM].Value;
        return RedirectToAction(nameof(Index));
    }

    [HasPermission(PermissionCodes.CaiDatEdit)]
    public async Task<IActionResult> Edit(int id)
    {
        var entity = await FindWithScopeAsync(id);
        if (entity == null) return NotFound();

        return View("Create", new TramTronViewModel
        {
            MATRAM = entity.MATRAM,
            TENTRAM = entity.TENTRAM ?? "",
            DIADIEM = entity.DIADIEM,
            SDT = entity.SDT,
            CONGSUAT = entity.CONGSUAT,
            SOTRAM = entity.SOTRAM,
            INPHIEUCP = entity.INPHIEUCP ?? false,
            TONTAI = entity.TONTAI ?? true,
            MACHUTRAM = entity.MACHUTRAM ?? 0
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [HasPermission(PermissionCodes.CaiDatEdit)]
    public async Task<IActionResult> Edit(TramTronViewModel model)
    {
        if (!ModelState.IsValid)
            return View("Create", model);

        model.TENTRAM = model.TENTRAM.Trim();
        model.DIADIEM = model.DIADIEM?.Trim();
        model.SDT = model.SDT?.Trim();
        model.CONGSUAT = model.CONGSUAT?.Trim();

        // Duplicate check: same TENTRAM, excluding self
        var tenantId = _tenantContext.TenantId ?? 0;
        var nameUpper = model.TENTRAM.ToUpper();
        var duplicateExists = await _context.McTramtrons.AnyAsync(x =>
            x.MATRAM != model.MATRAM &&
            x.MACHUTRAM == tenantId &&
            x.TENTRAM != null &&
            x.TENTRAM.Trim().ToUpper() == nameUpper);
        if (duplicateExists)
        {
            ModelState.AddModelError("TENTRAM", "Tên trạm trộn đã tồn tại.");
            return View("Create", model);
        }

        var entity = await FindWithScopeAsync(model.MATRAM);
        if (entity == null) return NotFound();

        entity.TENTRAM = model.TENTRAM;
        entity.DIADIEM = model.DIADIEM;
        entity.SDT = model.SDT;
        entity.CONGSUAT = model.CONGSUAT;
        entity.SOTRAM = model.SOTRAM;
        entity.INPHIEUCP = model.INPHIEUCP;
        entity.TONTAI = model.TONTAI;
        entity.ISSYNC = null;

        await _context.SaveChangesAsync();

        await _auditService.LogAsync(AuditActions.UpdateTramTron, "McTramtron", entity.MATRAM.ToString());

        TempData["Success"] = _localizer["TramTron_Updated", model.TENTRAM].Value;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [HasPermission(PermissionCodes.CaiDatDelete)]
    public async Task<IActionResult> Delete(int id)
    {
        var entity = await FindWithScopeAsync(id);
        if (entity == null) return NotFound();

        // Check children before deleting
        var childTypes = new List<string>();
        if (await _context.McCuavls.AnyAsync(c => c.MATRAM == id))
            childTypes.Add("cửa vật liệu");
        if (await _context.McMacbetongs.AnyAsync(m => m.MATRAM == id))
            childTypes.Add("cấp phối");
        if (await _context.McDathangtramtrons.AnyAsync(d => d.MATRAM == id))
            childTypes.Add("đặt hàng");
        if (await _context.McXes.AnyAsync(x => x.MATRAM == id))
            childTypes.Add("xe");

        if (childTypes.Count > 0)
        {
            TempData["Error"] = _localizer["TramTron_HasChildren", entity.TENTRAM ?? "", string.Join(", ", childTypes)].Value;
            return RedirectToAction(nameof(Index));
        }

        _context.McTramtrons.Remove(entity);
        await _context.SaveChangesAsync();

        await _auditService.LogAsync(AuditActions.DeleteTramTron, "McTramtron", id.ToString());

        TempData["Success"] = _localizer["TramTron_Deleted"].Value;
        return RedirectToAction(nameof(Index));
    }

    // ── Helpers ──

    /// <summary>
    /// Find entity with tenant scope validation.
    /// TenantAdmin can only access entities within their tenant.
    /// </summary>
    private async Task<VPCP.Core.Entities.Legacy.McTramtron?> FindWithScopeAsync(int id)
    {
        var entity = await _context.McTramtrons.FindAsync(id);
        if (entity == null) return null;

        if (!_tenantContext.IsSuperAdmin && entity.MACHUTRAM != _tenantContext.TenantId)
            return null;

        return entity;
    }
}
