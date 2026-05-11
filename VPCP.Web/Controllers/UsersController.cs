using System.Security.Claims;
using VPCP.Core.Constants;
using VPCP.Core.Entities;
using VPCP.Core.Interfaces;
using VPCP.Infrastructure.Authorization;
using VPCP.Infrastructure.Data;
using VPCP.Web.Models;
using VPCP.Web.Resources;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

namespace VPCP.Web.Controllers;

[Authorize]
public class UsersController : Controller
{
    private readonly AppDbContext _context;
    private readonly UserManager<AppUser> _userManager;
    private readonly ITenantContext _tenantContext;
    private readonly IAuditService _auditService;
    private readonly IConfiguration _configuration;
    private readonly IStringLocalizer<SharedResources> _localizer;

    public UsersController(AppDbContext context, UserManager<AppUser> userManager,
        ITenantContext tenantContext, IAuditService auditService, IConfiguration configuration,
        IStringLocalizer<SharedResources> localizer)
    {
        _context = context;
        _userManager = userManager;
        _tenantContext = tenantContext;
        _auditService = auditService;
        _configuration = configuration;
        _localizer = localizer;
    }

    [HasPermission(PermissionCodes.UsersView)]
    public async Task<IActionResult> Index([FromQuery] int? tenantId)
    {
        var currentUserIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var currentUserId = currentUserIdStr != null ? int.Parse(currentUserIdStr) : 0;

        var query = _context.Users.AsNoTracking()
            .Include(u => u.Tenant)
            .AsQueryable();

        if (!_tenantContext.IsSuperAdmin)
        {
            query = query.Where(u => u.TenantId == _tenantContext.TenantId);
        }
        else if (tenantId.HasValue)
        {
            if (tenantId.Value == 0)
                query = query.Where(u => u.TenantId == null);
            else
                query = query.Where(u => u.TenantId == tenantId.Value);
        }

        var usersRaw = await query.OrderBy(u => u.FullName).ToListAsync();

        // Current user's roles (for same-role check)
        var currentUserRoleIds = await _context.UserRoles
            .Where(ur => ur.UserId == currentUserId)
            .Select(ur => ur.RoleId).ToListAsync();
        var allowSameRoleDelete = _configuration.GetValue("UserPolicy:AllowSameRoleDelete", false);

        var users = new List<UserViewModel>();
        foreach (var u in usersRaw)
        {
            var roleIds = await _context.UserRoles
                .Where(ur => ur.UserId == u.Id)
                .Select(ur => ur.RoleId).ToListAsync();

            var roleNames = await _context.Roles
                .Where(r => roleIds.Contains(r.Id))
                .Select(r => r.Name!).ToListAsync();

            var groupNames = await _context.UserGroups
                .Where(ug => ug.UserId == u.Id)
                .Join(_context.Groups.IgnoreQueryFilters(), ug => ug.GroupId, g => g.Id, (ug, g) => g.Name)
                .ToListAsync();

            // Compute CanDelete
            var canDelete = true;
            if (u.Id == currentUserId)
                canDelete = false; // Cannot delete self
            else if (!allowSameRoleDelete && roleIds.Intersect(currentUserRoleIds).Any())
                canDelete = false; // Same role protection

            users.Add(new UserViewModel
            {
                Id = u.Id,
                FullName = u.FullName,
                Email = u.Email!,
                PhoneNumber = u.PhoneNumber,
                IsActive = u.IsActive,
                TenantId = u.TenantId,
                TenantName = u.Tenant?.Name,
                CreatedAt = u.CreatedAt,
                LastLoginAt = u.LastLoginAt,
                RoleNames = roleNames,
                GroupNames = groupNames,
                CanDelete = canDelete
            });
        }

        ViewBag.IsSuperAdmin = _tenantContext.IsSuperAdmin;
        ViewBag.FilterTenantId = tenantId;
        if (_tenantContext.IsSuperAdmin)
        {
            ViewBag.Tenants = await _context.Tenants.AsNoTracking()
                .OrderBy(t => t.Name).Select(t => new { t.Id, t.Name }).ToListAsync();
        }

        return View(users);
    }

    [HasPermission(PermissionCodes.UsersCreate)]
    public async Task<IActionResult> Create()
    {
        var model = new UserViewModel();
        await PopulateDropdowns(model);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [HasPermission(PermissionCodes.UsersCreate)]
    public async Task<IActionResult> Create(UserViewModel model)
    {
        if (string.IsNullOrEmpty(model.Password))
            ModelState.AddModelError("Password", "Mật khẩu là bắt buộc cho người dùng mới");

        if (!ModelState.IsValid)
        {
            await PopulateDropdowns(model);
            return View(model);
        }

        var user = new AppUser
        {
            UserName = model.Email,
            Email = model.Email,
            FullName = model.FullName,
            PhoneNumber = model.PhoneNumber,
            IsActive = model.IsActive,
            EmailConfirmed = true,
            // SuperAdmin can pick tenant; tenant admin's users belong to their tenant
            TenantId = _tenantContext.IsSuperAdmin ? model.TenantId : _tenantContext.TenantId
        };

        var result = await _userManager.CreateAsync(user, model.Password!);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
                ModelState.AddModelError("", error.Description);
            await PopulateDropdowns(model);
            return View(model);
        }

        await AssignRoles(user.Id, model.SelectedRoleIds);
        await AssignGroups(user.Id, model.SelectedGroupIds);

        await _auditService.LogAsync(AuditActions.CreateUser, "AppUser", user.Id.ToString(),
            newValues: new { user.Email, user.FullName, user.TenantId });

        TempData["Success"] = _localizer["Users_Created", model.FullName].Value;
        return RedirectToAction(nameof(Index));
    }

    [HasPermission(PermissionCodes.UsersEdit)]
    public async Task<IActionResult> Edit(int id)
    {
        var user = await _context.Users.Include(u => u.Tenant).FirstOrDefaultAsync(u => u.Id == id);
        if (user == null) return NotFound();
        if (!_tenantContext.IsSuperAdmin && user.TenantId != _tenantContext.TenantId) return Forbid();

        var model = new UserViewModel
        {
            Id = user.Id,
            FullName = user.FullName,
            Email = user.Email!,
            PhoneNumber = user.PhoneNumber,
            IsActive = user.IsActive,
            TenantId = user.TenantId,
            TenantName = user.Tenant?.Name,
            CreatedAt = user.CreatedAt,
            LastLoginAt = user.LastLoginAt,
            SelectedRoleIds = await _context.UserRoles
                .Where(ur => ur.UserId == id).Select(ur => ur.RoleId).ToListAsync(),
            SelectedGroupIds = await _context.UserGroups
                .Where(ug => ug.UserId == id).Select(ug => ug.GroupId).ToListAsync()
        };

        await PopulateDropdowns(model);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [HasPermission(PermissionCodes.UsersEdit)]
    public async Task<IActionResult> Edit(UserViewModel model)
    {
        ModelState.Remove("Password");
        ModelState.Remove("ConfirmPassword");

        if (!ModelState.IsValid)
        {
            await PopulateDropdowns(model);
            return View(model);
        }

        var user = await _context.Users.FindAsync(model.Id);
        if (user == null) return NotFound();
        if (!_tenantContext.IsSuperAdmin && user.TenantId != _tenantContext.TenantId) return Forbid();

        var oldValues = new { user.FullName, user.Email, user.IsActive, user.TenantId };

        user.FullName = model.FullName;
        user.Email = model.Email;
        user.UserName = model.Email;
        user.PhoneNumber = model.PhoneNumber;
        user.IsActive = model.IsActive;
        user.UpdatedAt = DateTime.Now;

        // SuperAdmin can change tenant assignment
        if (_tenantContext.IsSuperAdmin)
            user.TenantId = model.TenantId;

        await _userManager.UpdateAsync(user);

        if (!string.IsNullOrEmpty(model.Password))
        {
            var token = await _userManager.GeneratePasswordResetTokenAsync(user);
            await _userManager.ResetPasswordAsync(user, token, model.Password);
        }

        await AssignRoles(user.Id, model.SelectedRoleIds);
        await AssignGroups(user.Id, model.SelectedGroupIds);

        await _auditService.LogAsync(AuditActions.UpdateUser, "AppUser", user.Id.ToString(),
            oldValues, new { user.FullName, user.Email, user.IsActive, user.TenantId });

        TempData["Success"] = _localizer["Users_Updated", model.FullName].Value;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [HasPermission(PermissionCodes.UsersDelete)]
    public async Task<IActionResult> Delete(int id)
    {
        // Resolve current user ID
        var currentUserIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(currentUserIdStr) || !int.TryParse(currentUserIdStr, out var currentUserId))
            return Forbid();

        // 1. Cannot deactivate yourself
        if (currentUserId == id)
        {
            TempData["Error"] = _localizer["Users_CannotDeactivateSelf"].Value;
            return RedirectToAction(nameof(Index));
        }

        var user = await _context.Users.FindAsync(id);
        if (user == null) return NotFound();
        if (!_tenantContext.IsSuperAdmin && user.TenantId != _tenantContext.TenantId) return Forbid();

        // 2. Same-role protection
        var allowSameRoleDelete = _configuration.GetValue("UserPolicy:AllowSameRoleDelete", false);
        if (!allowSameRoleDelete)
        {
            var currentRoleIds = await _context.UserRoles
                .Where(ur => ur.UserId == currentUserId)
                .Select(ur => ur.RoleId).ToListAsync();

            var targetRoleIds = await _context.UserRoles
                .Where(ur => ur.UserId == id)
                .Select(ur => ur.RoleId).ToListAsync();

            var sharedRoles = currentRoleIds.Intersect(targetRoleIds).ToList();
            if (sharedRoles.Any())
            {
                var sharedNames = await _context.Roles
                    .Where(r => sharedRoles.Contains(r.Id))
                    .Select(r => r.Name).ToListAsync();

                TempData["Error"] = _localizer["Users_CannotDeactivateSharedRole", string.Join(", ", sharedNames)].Value;
                return RedirectToAction(nameof(Index));
            }
        }

        user.IsActive = false;
        await _userManager.UpdateAsync(user);
        await _auditService.LogAsync(AuditActions.DeactivateUser, "AppUser", user.Id.ToString());

        TempData["Success"] = _localizer["Users_Deactivated", user.FullName].Value;
        return RedirectToAction(nameof(Index));
    }

    private async Task AssignRoles(int userId, List<int> roleIds)
    {
        // Server-side: filter to allowed roles
        if (!_tenantContext.IsSuperAdmin)
        {
            List<int> allowedRoleIds;
            if (_tenantContext.IsTenantAdmin)
            {
                // TenantAdmin can assign: TenantAdmin system role + tenant custom roles
                var tenantAdminRoleId = await _context.Roles
                    .Where(r => r.Name == SystemRoles.TenantAdmin && r.IsSystemRole)
                    .Select(r => r.Id).FirstOrDefaultAsync();
                var customIds = await _context.Roles
                    .Where(r => r.TenantId == _tenantContext.TenantId && !r.IsSystemRole)
                    .Select(r => r.Id).ToListAsync();
                allowedRoleIds = customIds;
                if (tenantAdminRoleId != 0) allowedRoleIds.Add(tenantAdminRoleId);
            }
            else
            {
                allowedRoleIds = await _context.Roles
                    .Where(r => r.TenantId == _tenantContext.TenantId && !r.IsSystemRole)
                    .Select(r => r.Id).ToListAsync();
            }
            roleIds = roleIds.Where(id => allowedRoleIds.Contains(id)).ToList();
        }

        var existing = _context.UserRoles.Where(ur => ur.UserId == userId);
        _context.RemoveRange(existing);
        foreach (var roleId in roleIds)
            _context.Add(new IdentityUserRole<int> { UserId = userId, RoleId = roleId });
        await _context.SaveChangesAsync();
    }

    private async Task AssignGroups(int userId, List<Guid> groupIds)
    {
        // Server-side: filter out groups from other tenants
        if (!_tenantContext.IsSuperAdmin)
        {
            var allowedGroupIds = await _context.Groups
                .Where(g => g.TenantId == _tenantContext.TenantId)
                .Select(g => g.Id)
                .ToListAsync();
            groupIds = groupIds.Where(id => allowedGroupIds.Contains(id)).ToList();
        }

        var existing = _context.UserGroups.Where(ug => ug.UserId == userId);
        _context.RemoveRange(existing);
        foreach (var groupId in groupIds)
            _context.Add(new AppUserGroup { UserId = userId, GroupId = groupId });
        await _context.SaveChangesAsync();
    }

    private async Task PopulateDropdowns(UserViewModel model)
    {
        // Tenants (SuperAdmin only)
        if (_tenantContext.IsSuperAdmin)
        {
            model.AvailableTenants = await _context.Tenants.AsNoTracking()
                .OrderBy(t => t.Name)
                .Select(t => new TenantOption
                {
                    Id = t.Id,
                    Name = t.Name,
                    Selected = model.TenantId == t.Id
                })
                .ToListAsync();
        }

        // Roles — scoped by access level
        var rolesQuery = _context.Roles.AsQueryable();
        if (_tenantContext.IsSuperAdmin)
        {
            // SuperAdmin sees all roles
        }
        else if (_tenantContext.IsTenantAdmin)
        {
            // TenantAdmin: see TenantAdmin system role + tenant's custom roles
            rolesQuery = rolesQuery.Where(r =>
                (r.Name == SystemRoles.TenantAdmin && r.IsSystemRole) ||
                (r.TenantId == _tenantContext.TenantId && !r.IsSystemRole));
        }
        else
        {
            // Regular tenant user: only custom roles from their tenant
            rolesQuery = rolesQuery.Where(r =>
                r.TenantId == _tenantContext.TenantId && !r.IsSystemRole);
        }

        model.AvailableRoles = await rolesQuery
            .Select(r => new RoleOption { Id = r.Id, Name = r.Name!, Selected = model.SelectedRoleIds.Contains(r.Id) })
            .ToListAsync();

        // Groups — strictly scoped to same tenant
        var groupsQuery = _context.Groups.AsQueryable();
        if (!_tenantContext.IsSuperAdmin)
            groupsQuery = groupsQuery.Where(g => g.TenantId == _tenantContext.TenantId);

        model.AvailableGroups = await groupsQuery
            .Select(g => new GroupOption { Id = g.Id, Name = g.Name, Selected = model.SelectedGroupIds.Contains(g.Id) })
            .ToListAsync();
    }
}
