using VPCP.Core.Constants;
using VPCP.Core.Entities;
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
public class RolesController : Controller
{
    private readonly AppDbContext _context;
    private readonly ITenantContext _tenantContext;
    private readonly IAuditService _auditService;
    private readonly IStringLocalizer<SharedResources> _localizer;

    public RolesController(AppDbContext context, ITenantContext tenantContext, IAuditService auditService,
        IStringLocalizer<SharedResources> localizer)
    {
        _context = context;
        _tenantContext = tenantContext;
        _auditService = auditService;
        _localizer = localizer;
    }

    [HasPermission(PermissionCodes.RolesView)]
    public async Task<IActionResult> Index()
    {
        var query = _context.Roles.AsNoTracking().Include(r => r.Tenant).AsQueryable();

        if (!_tenantContext.IsSuperAdmin)
        {
            // Tenant users: see only their tenant's custom roles (not system roles)
            query = query.Where(r => r.TenantId == _tenantContext.TenantId && !r.IsSystemRole);
        }

        var roles = await query.OrderByDescending(r => r.IsSystemRole).ThenBy(r => r.Name)
            .Select(r => new RoleViewModel
            {
                Id = r.Id,
                Name = r.Name!,
                Description = r.Description,
                IsSystemRole = r.IsSystemRole,
                TenantName = r.Tenant != null ? r.Tenant.Name : null
            })
            .ToListAsync();

        ViewBag.IsSuperAdmin = _tenantContext.IsSuperAdmin;
        return View(roles);
    }

    [HasPermission(PermissionCodes.RolesCreate)]
    public async Task<IActionResult> Create()
    {
        var model = new RoleViewModel();
        await PopulatePermissions(model);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [HasPermission(PermissionCodes.RolesCreate)]
    public async Task<IActionResult> Create(RoleViewModel model)
    {
        if (!ModelState.IsValid)
        {
            await PopulatePermissions(model);
            return View(model);
        }

        var tenantId = _tenantContext.IsSuperAdmin ? (int?)null : _tenantContext.TenantId;

        // Check duplicate name within scope
        var normalized = model.Name.ToUpperInvariant();
        if (await _context.Roles.AnyAsync(r => r.NormalizedName == normalized && r.TenantId == tenantId))
        {
            ModelState.AddModelError("Name", "Tên vai trò đã tồn tại.");
            await PopulatePermissions(model);
            return View(model);
        }

        var allowedPermIds = await GetAllowedPermissionIds();
        var filteredPermIds = model.SelectedPermissionIds.Where(id => allowedPermIds.Contains(id)).ToList();

        var role = new AppRole
        {
            Name = model.Name,
            NormalizedName = normalized,
            Description = model.Description,
            TenantId = tenantId,
            IsSystemRole = false
        };

        _context.Roles.Add(role);
        await _context.SaveChangesAsync();

        foreach (var permId in filteredPermIds)
            _context.RolePermissions.Add(new AppRolePermission { RoleId = role.Id, PermissionId = permId });
        await _context.SaveChangesAsync();

        await _auditService.LogAsync(AuditActions.CreateRole, "AppRole", role.Id.ToString(),
            newValues: new { role.Name, role.TenantId });

        TempData["Success"] = _localizer["Roles_Created", model.Name].Value;
        return RedirectToAction(nameof(Index));
    }

    [HasPermission(PermissionCodes.RolesEdit)]
    public async Task<IActionResult> Edit(int id)
    {
        var role = await _context.Roles.FindAsync(id);
        if (role == null) return NotFound();

        // System roles can only be viewed/edited by SuperAdmin
        if (role.IsSystemRole && !_tenantContext.IsSuperAdmin) return Forbid();
        // Tenant custom roles: only same tenant
        if (!role.IsSystemRole && !_tenantContext.IsSuperAdmin && role.TenantId != _tenantContext.TenantId)
            return Forbid();

        var model = new RoleViewModel
        {
            Id = role.Id,
            Name = role.Name!,
            Description = role.Description,
            IsSystemRole = role.IsSystemRole,
            SelectedPermissionIds = await _context.RolePermissions
                .Where(rp => rp.RoleId == id).Select(rp => rp.PermissionId).ToListAsync()
        };

        await PopulatePermissions(model);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [HasPermission(PermissionCodes.RolesEdit)]
    public async Task<IActionResult> Edit(RoleViewModel model)
    {
        if (!ModelState.IsValid)
        {
            await PopulatePermissions(model);
            return View(model);
        }

        var role = await _context.Roles.FindAsync(model.Id);
        if (role == null) return NotFound();
        if (role.IsSystemRole && !_tenantContext.IsSuperAdmin) return Forbid();
        if (!role.IsSystemRole && !_tenantContext.IsSuperAdmin && role.TenantId != _tenantContext.TenantId)
            return Forbid();

        // System roles: only update description. Custom roles: update name + description.
        if (!role.IsSystemRole)
        {
            role.Name = model.Name;
            role.NormalizedName = model.Name.ToUpperInvariant();
        }
        role.Description = model.Description;
        await _context.SaveChangesAsync();

        // Update permissions (only for custom roles, not system roles)
        if (!role.IsSystemRole)
        {
            var allowedPermIds = await GetAllowedPermissionIds();
            var filteredPermIds = model.SelectedPermissionIds.Where(id => allowedPermIds.Contains(id)).ToList();

            var existing = _context.RolePermissions.Where(rp => rp.RoleId == role.Id);
            _context.RemoveRange(existing);
            foreach (var permId in filteredPermIds)
                _context.RolePermissions.Add(new AppRolePermission { RoleId = role.Id, PermissionId = permId });
            await _context.SaveChangesAsync();
        }

        await _auditService.LogAsync(AuditActions.UpdateRole, "AppRole", role.Id.ToString());

        TempData["Success"] = _localizer["Roles_Updated", role.Name ?? ""].Value;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [HasPermission(PermissionCodes.RolesDelete)]
    public async Task<IActionResult> Delete(int id)
    {
        var role = await _context.Roles.FindAsync(id);
        if (role == null) return NotFound();

        // System roles cannot be deleted
        if (role.IsSystemRole)
        {
            TempData["Error"] = _localizer["Roles_CannotDeleteSystem"].Value;
            return RedirectToAction(nameof(Index));
        }

        if (!_tenantContext.IsSuperAdmin && role.TenantId != _tenantContext.TenantId)
            return Forbid();

        _context.Roles.Remove(role);
        await _context.SaveChangesAsync();
        await _auditService.LogAsync(AuditActions.DeleteRole, "AppRole", id.ToString());

        TempData["Success"] = _localizer["Roles_Deleted"].Value;
        return RedirectToAction(nameof(Index));
    }

    /// <summary>
    /// Returns permission IDs the current user can assign to roles.
    /// SuperAdmin: all permissions.
    /// TenantAdmin/user: only the tenant's permission pool (minus system-only).
    /// </summary>
    private async Task<HashSet<Guid>> GetAllowedPermissionIds()
    {
        if (_tenantContext.IsSuperAdmin)
        {
            return (await _context.Permissions.Select(p => p.Id).ToListAsync()).ToHashSet();
        }

        // Tenant scope: only permissions from the tenant's pool
        if (_tenantContext.TenantId.HasValue)
        {
            return (await _context.TenantPermissions
                .Where(tp => tp.TenantId == _tenantContext.TenantId.Value)
                .Select(tp => tp.PermissionId)
                .ToListAsync()).ToHashSet();
        }

        return new HashSet<Guid>();
    }

    private async Task PopulatePermissions(RoleViewModel model)
    {
        List<Permission> permissions;

        if (_tenantContext.IsSuperAdmin)
        {
            permissions = await _context.Permissions
                .OrderBy(p => p.Module).ThenBy(p => p.DisplayOrder)
                .ToListAsync();
        }
        else if (_tenantContext.TenantId.HasValue)
        {
            // Only show permissions from the tenant's pool
            var tenantPermIds = await _context.TenantPermissions
                .Where(tp => tp.TenantId == _tenantContext.TenantId.Value)
                .Select(tp => tp.PermissionId)
                .ToListAsync();

            permissions = await _context.Permissions
                .Where(p => tenantPermIds.Contains(p.Id))
                .OrderBy(p => p.Module).ThenBy(p => p.DisplayOrder)
                .ToListAsync();
        }
        else
        {
            permissions = new List<Permission>();
        }

        model.AvailablePermissions = permissions.Select(p => new PermissionOption
        {
            Id = p.Id,
            Code = p.Code,
            Name = p.Name,
            Module = p.Module,
            Selected = model.SelectedPermissionIds.Contains(p.Id)
        }).ToList();
    }
}
