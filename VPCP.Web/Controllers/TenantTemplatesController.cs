using VPCP.Core.Constants;
using VPCP.Core.Entities;
using VPCP.Core.Interfaces;
using VPCP.Infrastructure.Authorization;
using VPCP.Infrastructure.Data;
using VPCP.Web.Resources;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using System.Security.Claims;

namespace VPCP.Web.Controllers;

[Authorize]
[HasPermission(PermissionCodes.TemplatesView)]
public class TenantTemplatesController : Controller
{
    private readonly AppDbContext _context;
    private readonly IAuditService _auditService;
    private readonly ITenantContext _tenantContext;
    private readonly IWebHostEnvironment _env;
    private readonly IStringLocalizer<SharedResources> _localizer;
    private readonly IPermissionService _permissionService;

    public TenantTemplatesController(
        AppDbContext context,
        IAuditService auditService,
        ITenantContext tenantContext,
        IWebHostEnvironment env,
        IStringLocalizer<SharedResources> localizer,
        IPermissionService permissionService)
    {
        _context = context;
        _auditService = auditService;
        _tenantContext = tenantContext;
        _env = env;
        _localizer = localizer;
        _permissionService = permissionService;
    }

    // GET /TenantTemplates
    public async Task<IActionResult> Index()
    {
        var tenantId = _tenantContext.TenantId ?? 0;

        // Section 1: Template list (soft-delete filter via IsDeleted)
        var templates = await _context.TenantTemplates
            .Where(t => t.TenantId == tenantId && !t.IsDeleted)
            .OrderByDescending(t => t.UploadedAt)
            .ToListAsync();

        // Section 2: Current button mappings for this tenant
        var mappings = await _context.TenantButtonMappings
            .Where(m => m.TenantId == tenantId)
            .ToListAsync();

        // Section 3: All DocxPlaceholders (global, read-only)
        var placeholders = await _context.DocxPlaceholders
            .OrderBy(p => p.IsCollection)
            .ThenBy(p => p.FieldName)
            .ToListAsync();

        // Permission ViewBag flags
        var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (int.TryParse(userIdStr, out var userId))
        {
            var perms = await _permissionService.GetUserPermissionsAsync(userId);
            ViewBag.CanUpload    = perms.Contains(PermissionCodes.TemplatesUpload);
            ViewBag.CanDelete    = perms.Contains(PermissionCodes.TemplatesDelete);
            ViewBag.CanConfigure = perms.Contains(PermissionCodes.TemplatesConfigure);
        }
        else
        {
            ViewBag.CanUpload = ViewBag.CanDelete = ViewBag.CanConfigure = false;
        }

        ViewBag.Templates = templates;
        ViewBag.Mappings = mappings;
        ViewBag.Placeholders = placeholders;

        return View();
    }

    // POST /TenantTemplates/Upload
    [HttpPost]
    [ValidateAntiForgeryToken]
    [HasPermission(PermissionCodes.TemplatesUpload)]
    public async Task<IActionResult> Upload(IFormFile templateFile, string displayName)
    {
        if (string.IsNullOrWhiteSpace(displayName))
        {
            TempData["Error"] = _localizer["Templates_UploadErrorGeneric"].Value;
            return RedirectToAction(nameof(Index));
        }

        if (templateFile == null || templateFile.Length == 0)
        {
            TempData["Error"] = _localizer["Templates_UploadErrorGeneric"].Value;
            return RedirectToAction(nameof(Index));
        }

        var ext = Path.GetExtension(templateFile.FileName).ToLowerInvariant();
        if (ext != ".docx")
        {
            TempData["Error"] = _localizer["Templates_UploadErrorExtension"].Value;
            return RedirectToAction(nameof(Index));
        }

        if (templateFile.Length > 5 * 1024 * 1024)
        {
            TempData["Error"] = _localizer["Templates_UploadErrorSize"].Value;
            return RedirectToAction(nameof(Index));
        }

        var tenantId = _tenantContext.TenantId ?? 0;
        var storedName = await SaveTemplateAsync(templateFile, tenantId);
        if (storedName == null)
        {
            TempData["Error"] = _localizer["Templates_UploadErrorGeneric"].Value;
            return RedirectToAction(nameof(Index));
        }

        var template = new TenantTemplate
        {
            TenantId = tenantId,
            FileName = templateFile.FileName,
            DisplayName = displayName.Trim(),
            StoredName = storedName,
            FileSizeBytes = templateFile.Length,
            UploadedAt = DateTime.Now,
            UploadedByUserId = 0  // ITenantContext has no UserId; tracked via audit log
        };

        _context.TenantTemplates.Add(template);
        await _context.SaveChangesAsync();

        await _auditService.LogAsync(AuditActions.TemplateUpload, "TenantTemplate", template.Id.ToString(),
            newValues: new { template.FileName, template.DisplayName, template.TenantId });

        TempData["Success"] = string.Format(_localizer["Templates_UploadSuccess"].Value, template.DisplayName);
        return RedirectToAction(nameof(Index));
    }

    // POST /TenantTemplates/Delete
    [HttpPost]
    [ValidateAntiForgeryToken]
    [HasPermission(PermissionCodes.TemplatesDelete)]
    public async Task<IActionResult> Delete(Guid id)
    {
        var tenantId = _tenantContext.TenantId ?? 0;
        var template = await _context.TenantTemplates
            .FirstOrDefaultAsync(t => t.Id == id && t.TenantId == tenantId);
        if (template == null) return NotFound();

        // Soft-delete (IsDeleted = true) per BaseEntity convention
        template.IsDeleted = true;
        template.UpdatedAt = DateTime.Now;

        // Delete physical file from disk
        var filePath = Path.Combine(_env.WebRootPath, "uploads", "tenants",
            template.TenantId.ToString(), "templates", template.StoredName);
        if (System.IO.File.Exists(filePath))
            System.IO.File.Delete(filePath);

        // Soft-delete does NOT fire SQL ON DELETE cascades, so we explicitly null out
        // any TenantButtonMapping rows that reference this template.
        // This keeps the DB clean and prevents stale FK references after soft-delete.
        var affectedMappings = await _context.TenantButtonMappings
            .Where(m => m.TenantTemplateId == id)
            .ToListAsync();
        foreach (var mapping in affectedMappings)
            mapping.TenantTemplateId = null;

        await _context.SaveChangesAsync();

        await _auditService.LogAsync(AuditActions.TemplateDelete, "TenantTemplate", id.ToString());

        TempData["Success"] = _localizer["Templates_DeleteSuccess"].Value;
        return RedirectToAction(nameof(Index));
    }

    // POST /TenantTemplates/SaveButtonMapping
    [HttpPost]
    [ValidateAntiForgeryToken]
    [HasPermission(PermissionCodes.TemplatesConfigure)]
    public async Task<IActionResult> SaveButtonMapping(
        Guid? button1, Guid? button2, Guid? button3, Guid? button4)
    {
        var tenantId = _tenantContext.TenantId ?? 0;
        var buttonValues = new Dictionary<int, Guid?>
        {
            { 1, button1 },
            { 2, button2 },
            { 3, button3 },
            { 4, button4 }
        };

        foreach (var (buttonIndex, templateId) in buttonValues)
        {
            // Verify that templateId (if non-null) belongs to this tenant
            if (templateId.HasValue)
            {
                var templateExists = await _context.TenantTemplates
                    .AnyAsync(t => t.Id == templateId.Value && t.TenantId == tenantId && !t.IsDeleted);
                if (!templateExists)
                {
                    TempData["Error"] = _localizer["Templates_UploadErrorGeneric"].Value;
                    return RedirectToAction(nameof(Index));
                }
            }

            var existing = await _context.TenantButtonMappings
                .FirstOrDefaultAsync(m => m.TenantId == tenantId && m.ButtonIndex == buttonIndex);

            if (templateId.HasValue)
            {
                // Upsert: set or update the mapping
                if (existing == null)
                {
                    _context.TenantButtonMappings.Add(new TenantButtonMapping
                    {
                        TenantId = tenantId,
                        ButtonIndex = buttonIndex,
                        TenantTemplateId = templateId
                    });
                }
                else
                {
                    existing.TenantTemplateId = templateId;
                }
            }
            else
            {
                // null selected ("–– Không dùng ––") → remove mapping row if exists
                if (existing != null)
                    _context.TenantButtonMappings.Remove(existing);
            }
        }

        await _context.SaveChangesAsync();

        await _auditService.LogAsync(AuditActions.TemplateButtonMap, "TenantButtonMapping", null,
            newValues: new { TenantId = tenantId, Button1 = button1, Button2 = button2, Button3 = button3, Button4 = button4 });

        TempData["Success"] = _localizer["Templates_MappingSaved"].Value;
        return RedirectToAction(nameof(Index));
    }

    // ── Private helpers ──

    private async Task<string?> SaveTemplateAsync(IFormFile file, int tenantId)
    {
        var dir = Path.Combine(_env.WebRootPath, "uploads", "tenants", tenantId.ToString(), "templates");
        Directory.CreateDirectory(dir);

        var storedName = $"{Guid.NewGuid()}.docx";
        var filePath = Path.Combine(dir, storedName);

        try
        {
            await using var stream = new FileStream(filePath, FileMode.Create);
            await file.CopyToAsync(stream);
            return storedName;
        }
        catch (Exception)
        {
            // Clean up partial file on failure
            if (System.IO.File.Exists(filePath)) System.IO.File.Delete(filePath);
            return null;
        }
    }
}
