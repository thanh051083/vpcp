using VPCP.Core.Constants;
using VPCP.Core.Entities;
using VPCP.Core.Interfaces;
using VPCP.Infrastructure.Authorization;
using VPCP.Infrastructure.Data;
using VPCP.Web.Resources;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

namespace VPCP.Web.Controllers;

[Authorize]
[HasPermission(PermissionCodes.MenuAdminView)]
public class MenuAdminController : Controller
{
    private readonly IMenuService _menuService;
    private readonly IAuditService _auditService;
    private readonly AppDbContext _context;
    private readonly IStringLocalizer<SharedResources> _localizer;

    public MenuAdminController(IMenuService menuService,
        IAuditService auditService,
        AppDbContext context,
        IStringLocalizer<SharedResources> localizer)
    {
        _menuService = menuService;
        _auditService = auditService;
        _context = context;
        _localizer = localizer;
    }

    public async Task<IActionResult> Index()
    {
        var items = await _menuService.GetAllItemsForAdminAsync();
        return View(items);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult ClearCache()
    {
        _menuService.InvalidateCache();
        TempData["Success"] = _localizer["MenuAdmin_CacheClearedSuccess"].Value;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [HasPermission(PermissionCodes.MenuAdminEdit)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveConfig([FromBody] SaveConfigRequest request)
    {
        if (request?.Items == null || !request.Items.Any())
            return BadRequest("No items provided.");

        if (request.Items.Count > 50)
            return BadRequest("Too many items.");
        if (request.Items.Any(i => string.IsNullOrWhiteSpace(i.MenuKey) || i.MenuKey.Length > 100))
            return BadRequest("Invalid MenuKey.");

        var existingKeys = request.Items.Select(i => i.MenuKey).ToList();
        var existing = await _context.MenuItemConfigs
            .IgnoreQueryFilters()
            .Where(m => existingKeys.Contains(m.MenuKey))
            .ToDictionaryAsync(m => m.MenuKey);

        var now = DateTime.UtcNow;
        var user = User.Identity?.Name ?? "system";

        foreach (var item in request.Items)
        {
            if (existing.TryGetValue(item.MenuKey, out var row))
            {
                row.IsDeleted     = false;
                row.Order         = item.Order;
                row.IsHidden      = item.IsHidden;
                row.ParentMenuKey = item.ParentMenuKey;
                if (item.DisplayName != null)
                    row.DisplayName = item.DisplayName;
                row.UpdatedAt     = now;
                row.UpdatedBy     = user;
            }
            else
            {
                _context.MenuItemConfigs.Add(new MenuItemConfig
                {
                    MenuKey       = item.MenuKey,
                    ParentMenuKey = item.ParentMenuKey,
                    Order         = item.Order,
                    IsHidden      = item.IsHidden,
                    DisplayName   = item.DisplayName,
                    CreatedAt     = now,
                    CreatedBy     = user
                });
            }
        }

        await _context.SaveChangesAsync();
        _menuService.InvalidateCache();
        await _auditService.LogAsync(AuditActions.MenuConfigSave, "MenuItemConfig", null,
            null, new { itemCount = request.Items.Count });

        return Ok();
    }

    [HttpPost]
    [HasPermission(PermissionCodes.MenuAdminEdit)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetConfig()
    {
        await _context.MenuItemConfigs.IgnoreQueryFilters()
            .Where(m => !m.IsDeleted)
            .ExecuteUpdateAsync(s => s
                .SetProperty(m => m.IsDeleted, true)
                .SetProperty(m => m.UpdatedAt, DateTime.UtcNow)
                .SetProperty(m => m.UpdatedBy, User.Identity!.Name ?? "system"));

        _menuService.InvalidateCache();
        await _auditService.LogAsync(AuditActions.MenuConfigReset, "MenuItemConfig", null, null, null);

        return Ok();
    }

    [HttpPost]
    [HasPermission(PermissionCodes.MenuAdminEdit)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteMenuItem([FromBody] DeleteMenuItemRequest request)
    {
        if (string.IsNullOrWhiteSpace(request?.MenuKey) || request.MenuKey.Length > 100)
            return BadRequest("Invalid MenuKey.");

        var user = User.Identity?.Name ?? "system";

        // Ensure defaults are in DB so sidebar stays consistent after deletion
        await _menuService.EnsureDefaultsSeededAsync(user);

        var now = DateTime.UtcNow;

        // Soft-delete the target; move its children to root level
        var target = await _context.MenuItemConfigs
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(m => m.MenuKey == request.MenuKey && !m.IsDeleted);

        if (target == null)
            return NotFound();

        target.IsDeleted  = true;
        target.UpdatedAt  = now;
        target.UpdatedBy  = user;

        // Re-parent children to root (ParentMenuKey = null) so they remain accessible
        await _context.MenuItemConfigs
            .Where(m => m.ParentMenuKey == request.MenuKey)
            .ExecuteUpdateAsync(s => s
                .SetProperty(m => m.ParentMenuKey, (string?)null)
                .SetProperty(m => m.UpdatedAt, now)
                .SetProperty(m => m.UpdatedBy, user));

        await _context.SaveChangesAsync();
        _menuService.InvalidateCache();
        await _auditService.LogAsync(AuditActions.MenuItemDelete, "MenuItemConfig", request.MenuKey, null, null);

        return Ok();
    }

    [HttpPost]
    [HasPermission(PermissionCodes.MenuAdminEdit)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateGroup([FromBody] CreateGroupRequest request)
    {
        if (string.IsNullOrWhiteSpace(request?.DisplayName) || request.DisplayName.Length > 200)
            return BadRequest("Invalid display name.");

        var user = User.Identity?.Name ?? "system";

        // Ensure defaults are in DB so the new group joins a consistent set
        await _menuService.EnsureDefaultsSeededAsync(user);

        // Generate a unique MenuKey for custom groups
        var menuKey = $"Custom.{Guid.NewGuid():N}";
        var maxOrder = await _context.MenuItemConfigs
            .IgnoreQueryFilters()
            .Where(m => !m.IsDeleted && m.ParentMenuKey == null)
            .MaxAsync(m => (int?)m.Order) ?? 0;

        var now = DateTime.UtcNow;
        var group = new MenuItemConfig
        {
            MenuKey     = menuKey,
            ParentMenuKey = null,
            Order       = maxOrder + 1,
            IsHidden    = false,
            IsGroup     = true,
            Icon        = string.IsNullOrWhiteSpace(request.Icon) ? "ti-folder" : request.Icon.Trim(),
            DisplayName = request.DisplayName.Trim(),
            CreatedAt   = now,
            CreatedBy   = user,
        };

        _context.MenuItemConfigs.Add(group);
        await _context.SaveChangesAsync();
        _menuService.InvalidateCache();
        await _auditService.LogAsync(AuditActions.MenuGroupCreate, "MenuItemConfig", menuKey,
            null, new { displayName = group.DisplayName });

        return Ok(new { menuKey });
    }
}

public record SaveConfigRequest(IList<SaveConfigItem> Items);
public record SaveConfigItem(string MenuKey, int Order, bool IsHidden, string? ParentMenuKey, string? DisplayName);
public record DeleteMenuItemRequest(string MenuKey);
public record CreateGroupRequest(string DisplayName, string? Icon);
