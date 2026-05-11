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
public class GroupsController : Controller
{
    private readonly AppDbContext _context;
    private readonly ITenantContext _tenantContext;
    private readonly IAuditService _auditService;
    private readonly IStringLocalizer<SharedResources> _localizer;

    public GroupsController(AppDbContext context, ITenantContext tenantContext, IAuditService auditService,
        IStringLocalizer<SharedResources> localizer)
    {
        _context = context;
        _tenantContext = tenantContext;
        _auditService = auditService;
        _localizer = localizer;
    }

    [HasPermission(PermissionCodes.GroupsView)]
    public async Task<IActionResult> Index([FromQuery] int? tenantId)
    {
        var query = _context.Groups.AsNoTracking().Include(g => g.Tenant).AsQueryable();

        if (!_tenantContext.IsSuperAdmin)
        {
            query = query.Where(g => g.TenantId == _tenantContext.TenantId);
        }
        else if (tenantId.HasValue)
        {
            if (tenantId.Value == 0)
                query = query.Where(g => g.TenantId == null);
            else
                query = query.Where(g => g.TenantId == tenantId.Value);
        }

        var groups = await query.OrderBy(g => g.Name)
            .Select(g => new GroupViewModel
            {
                Id = g.Id,
                Name = g.Name,
                Description = g.Description,
                TenantId = g.TenantId,
                TenantName = g.Tenant != null ? g.Tenant.Name : null,
                MemberCount = g.UserGroups.Count
            })
            .ToListAsync();

        ViewBag.IsSuperAdmin = _tenantContext.IsSuperAdmin;
        ViewBag.FilterTenantId = tenantId;
        if (_tenantContext.IsSuperAdmin)
        {
            ViewBag.Tenants = await _context.Tenants.AsNoTracking()
                .OrderBy(t => t.Name).Select(t => new { t.Id, t.Name }).ToListAsync();
        }

        return View(groups);
    }

    [HasPermission(PermissionCodes.GroupsCreate)]
    public async Task<IActionResult> Create()
    {
        var model = new GroupViewModel();
        await PopulateDropdowns(model);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [HasPermission(PermissionCodes.GroupsCreate)]
    public async Task<IActionResult> Create(GroupViewModel model)
    {
        if (!ModelState.IsValid)
        {
            await PopulateDropdowns(model);
            return View(model);
        }

        var group = new AppGroup
        {
            Name = model.Name,
            Description = model.Description,
            TenantId = _tenantContext.IsSuperAdmin ? model.TenantId : _tenantContext.TenantId
        };

        _context.Groups.Add(group);
        await _context.SaveChangesAsync();

        // Server-side: filter roles to allowed scope
        var allowedRoleIds = await GetAllowedRoleIds();
        foreach (var roleId in model.SelectedRoleIds.Where(id => allowedRoleIds.Contains(id)))
            _context.GroupRoles.Add(new AppGroupRole { GroupId = group.Id, RoleId = roleId });
        await _context.SaveChangesAsync();

        await _auditService.LogAsync(AuditActions.CreateGroup, "AppGroup", group.Id.ToString(),
            newValues: new { group.Name, group.TenantId });

        TempData["Success"] = _localizer["Groups_Created", model.Name].Value;
        return RedirectToAction(nameof(Index));
    }

    [HasPermission(PermissionCodes.GroupsEdit)]
    public async Task<IActionResult> Edit(Guid id)
    {
        var group = await _context.Groups.Include(g => g.Tenant).FirstOrDefaultAsync(g => g.Id == id);
        if (group == null) return NotFound();
        if (!_tenantContext.IsSuperAdmin && group.TenantId != _tenantContext.TenantId) return Forbid();

        var model = new GroupViewModel
        {
            Id = group.Id,
            Name = group.Name,
            Description = group.Description,
            TenantId = group.TenantId,
            TenantName = group.Tenant?.Name,
            SelectedRoleIds = await _context.GroupRoles
                .Where(gr => gr.GroupId == id).Select(gr => gr.RoleId).ToListAsync()
        };

        await PopulateDropdowns(model);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [HasPermission(PermissionCodes.GroupsEdit)]
    public async Task<IActionResult> Edit(GroupViewModel model)
    {
        if (!ModelState.IsValid)
        {
            await PopulateDropdowns(model);
            return View(model);
        }

        var group = await _context.Groups.FindAsync(model.Id);
        if (group == null) return NotFound();
        if (!_tenantContext.IsSuperAdmin && group.TenantId != _tenantContext.TenantId) return Forbid();

        group.Name = model.Name;
        group.Description = model.Description;
        group.UpdatedAt = DateTime.Now;

        if (_tenantContext.IsSuperAdmin)
            group.TenantId = model.TenantId;

        await _context.SaveChangesAsync();

        var existing = _context.GroupRoles.Where(gr => gr.GroupId == group.Id);
        _context.RemoveRange(existing);
        var allowedRoleIds = await GetAllowedRoleIds();
        foreach (var roleId in model.SelectedRoleIds.Where(id => allowedRoleIds.Contains(id)))
            _context.GroupRoles.Add(new AppGroupRole { GroupId = group.Id, RoleId = roleId });
        await _context.SaveChangesAsync();

        await _auditService.LogAsync(AuditActions.UpdateGroup, "AppGroup", group.Id.ToString());

        TempData["Success"] = _localizer["Groups_Updated", model.Name].Value;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [HasPermission(PermissionCodes.GroupsDelete)]
    public async Task<IActionResult> Delete(Guid id)
    {
        var group = await _context.Groups.FindAsync(id);
        if (group == null) return NotFound();
        if (!_tenantContext.IsSuperAdmin && group.TenantId != _tenantContext.TenantId) return Forbid();

        group.IsDeleted = true;
        await _context.SaveChangesAsync();
        await _auditService.LogAsync(AuditActions.DeleteGroup, "AppGroup", id.ToString());

        TempData["Success"] = _localizer["Groups_Deleted"].Value;
        return RedirectToAction(nameof(Index));
    }

    private async Task<HashSet<int>> GetAllowedRoleIds()
    {
        var query = _context.Roles.AsQueryable();
        if (!_tenantContext.IsSuperAdmin)
            query = query.Where(r => r.TenantId == _tenantContext.TenantId && !r.IsSystemRole);
        return (await query.Select(r => r.Id).ToListAsync()).ToHashSet();
    }

    private async Task PopulateDropdowns(GroupViewModel model)
    {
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

        var rolesQuery = _context.Roles.AsQueryable();
        if (_tenantContext.IsSuperAdmin)
        {
            // SuperAdmin sees all
        }
        else
        {
            // Tenant scope: only custom roles from this tenant
            rolesQuery = rolesQuery.Where(r =>
                r.TenantId == _tenantContext.TenantId && !r.IsSystemRole);
        }

        model.AvailableRoles = await rolesQuery
            .Select(r => new RoleOption { Id = r.Id, Name = r.Name!, Selected = model.SelectedRoleIds.Contains(r.Id) })
            .ToListAsync();
    }
}
