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
[HasPermission(PermissionCodes.TenantsView)]
public class TenantsController : Controller
{
    private readonly AppDbContext _context;
    private readonly IAuditService _auditService;
    private readonly IStringLocalizer<SharedResources> _localizer;

    public TenantsController(AppDbContext context, IAuditService auditService,
        IStringLocalizer<SharedResources> localizer)
    {
        _context = context;
        _auditService = auditService;
        _localizer = localizer;
    }

    public async Task<IActionResult> Index()
    {
        var tenants = await _context.Tenants
            .AsNoTracking()
            .OrderBy(t => t.Name)
            .Select(t => new TenantViewModel
            {
                Id = t.Id,
                Name = t.Name,
                Code = t.Code,
                Description = t.Description,
                ContactEmail = t.ContactEmail,
                IsActive = t.IsActive,
                UserCount = t.Users.Count,
                CreatedAt = t.CreatedAt
            })
            .ToListAsync();

        return View(tenants);
    }

    [HasPermission(PermissionCodes.TenantsCreate)]
    public IActionResult Create()
    {
        return View(new TenantViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [HasPermission(PermissionCodes.TenantsCreate)]
    public async Task<IActionResult> Create(TenantViewModel model)
    {
        if (!ModelState.IsValid) return View(model);

        if (await _context.Tenants.AnyAsync(t => t.Code == model.Code))
        {
            ModelState.AddModelError("Code", "Mã này đã được sử dụng.");
            return View(model);
        }

        var tenant = new Tenant
        {
            Name = model.Name,
            Code = model.Code.ToUpperInvariant(),
            Description = model.Description,
            ContactEmail = model.ContactEmail,
            ContactPhone = model.ContactPhone,
            Address = model.Address,
            IsActive = model.IsActive
        };

        _context.Tenants.Add(tenant);
        await _context.SaveChangesAsync();

        await _auditService.LogAsync(AuditActions.CreateTenant, "Tenant", tenant.Id.ToString(),
            newValues: new { tenant.Name, tenant.Code });

        TempData["Success"] = _localizer["Tenants_Created", model.Name].Value;
        return RedirectToAction(nameof(Index));
    }

    [HasPermission(PermissionCodes.TenantsEdit)]
    public async Task<IActionResult> Edit(int id)
    {
        var tenant = await _context.Tenants.FindAsync(id);
        if (tenant == null) return NotFound();

        return View(new TenantViewModel
        {
            Id = tenant.Id,
            Name = tenant.Name,
            Code = tenant.Code,
            Description = tenant.Description,
            ContactEmail = tenant.ContactEmail,
            ContactPhone = tenant.ContactPhone,
            Address = tenant.Address,
            IsActive = tenant.IsActive,
            CreatedAt = tenant.CreatedAt
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [HasPermission(PermissionCodes.TenantsEdit)]
    public async Task<IActionResult> Edit(TenantViewModel model)
    {
        if (!ModelState.IsValid) return View(model);

        var tenant = await _context.Tenants.FindAsync(model.Id);
        if (tenant == null) return NotFound();

        tenant.Name = model.Name;
        tenant.Description = model.Description;
        tenant.ContactEmail = model.ContactEmail;
        tenant.ContactPhone = model.ContactPhone;
        tenant.Address = model.Address;
        tenant.IsActive = model.IsActive;
        tenant.UpdatedAt = DateTime.Now;

        await _context.SaveChangesAsync();

        await _auditService.LogAsync(AuditActions.UpdateTenant, "Tenant", tenant.Id.ToString());

        TempData["Success"] = _localizer["Tenants_Updated", model.Name].Value;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [HasPermission(PermissionCodes.TenantsDelete)]
    public async Task<IActionResult> Delete(int id)
    {
        var tenant = await _context.Tenants.FindAsync(id);
        if (tenant == null) return NotFound();

        tenant.IsDeleted = true;
        tenant.IsActive = false;
        await _context.SaveChangesAsync();

        await _auditService.LogAsync(AuditActions.DeleteTenant, "Tenant", id.ToString());

        TempData["Success"] = _localizer["Tenants_Deactivated"].Value;
        return RedirectToAction(nameof(Index));
    }
}
