using VPCP.Core.Constants;
using VPCP.Core.Interfaces;
using VPCP.Infrastructure.Authorization;
using VPCP.Web.Models;
using VPCP.Web.Resources;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.Processing;

namespace VPCP.Web.Controllers;

[Authorize]
[HasPermission(PermissionCodes.SettingsView)]
public class SettingsController : Controller
{
    private readonly ISystemSettingService _settingService;
    private readonly IAuditService _auditService;
    private readonly IWebHostEnvironment _env;
    private readonly IStringLocalizer<SharedResources> _localizer;

    public SettingsController(ISystemSettingService settingService,
        IAuditService auditService, IWebHostEnvironment env,
        IStringLocalizer<SharedResources> localizer)
    {
        _settingService = settingService;
        _auditService = auditService;
        _env = env;
        _localizer = localizer;
    }

    public async Task<IActionResult> Index()
    {
        var all = await _settingService.GetAllAsync();

        var model = new SystemSettingsViewModel
        {
            LogoUrl = all.GetValueOrDefault(SettingKeys.LogoUrl),
            FaviconUrl = all.GetValueOrDefault(SettingKeys.FaviconUrl),
            SiteName = all.GetValueOrDefault(SettingKeys.SiteName),
            SmtpHost = all.GetValueOrDefault(SettingKeys.SmtpHost),
            SmtpPort = int.TryParse(all.GetValueOrDefault(SettingKeys.SmtpPort), out var port) ? port : null,
            SmtpUsername = all.GetValueOrDefault(SettingKeys.SmtpUsername),
            SmtpPassword = all.GetValueOrDefault(SettingKeys.SmtpPassword),
            SmtpUseSsl = all.GetValueOrDefault(SettingKeys.SmtpUseSsl) == "true",
            SmtpFromEmail = all.GetValueOrDefault(SettingKeys.SmtpFromEmail),
            SmtpFromName = all.GetValueOrDefault(SettingKeys.SmtpFromName),
            AuditRetentionDays = int.TryParse(all.GetValueOrDefault(SettingKeys.AuditRetentionDays), out var days) ? days : 0,
        };

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [HasPermission(PermissionCodes.SettingsEdit)]
    public async Task<IActionResult> Index(SystemSettingsViewModel model, IFormFile? logoFile, IFormFile? faviconFile)
    {
        if (!ModelState.IsValid) return View(model);

        var userName = User.Identity?.Name;

        // Handle logo upload
        if (logoFile is { Length: > 0 })
        {
            var logoPath = await SaveUploadAsync(logoFile, "logo");
            if (logoPath != null)
                model.LogoUrl = logoPath;
        }

        // Handle favicon upload (auto-convert PNG/JPG → ICO)
        if (faviconFile is { Length: > 0 })
        {
            var faviconPath = await SaveFaviconAsync(faviconFile);
            if (faviconPath != null)
                model.FaviconUrl = faviconPath;
        }

        var settings = new Dictionary<string, string?>
        {
            [SettingKeys.SiteName] = model.SiteName,
            [SettingKeys.SmtpHost] = model.SmtpHost,
            [SettingKeys.SmtpPort] = model.SmtpPort?.ToString(),
            [SettingKeys.SmtpUsername] = model.SmtpUsername,
            [SettingKeys.SmtpUseSsl] = model.SmtpUseSsl ? "true" : "false",
            [SettingKeys.SmtpFromEmail] = model.SmtpFromEmail,
            [SettingKeys.SmtpFromName] = model.SmtpFromName,
            [SettingKeys.AuditRetentionDays] = model.AuditRetentionDays.ToString(),
        };

        // Only update password if provided (not blank)
        if (!string.IsNullOrEmpty(model.SmtpPassword))
            settings[SettingKeys.SmtpPassword] = model.SmtpPassword;

        // Only update logo/favicon if just uploaded
        if (model.LogoUrl != null)
            settings[SettingKeys.LogoUrl] = model.LogoUrl;
        if (model.FaviconUrl != null)
            settings[SettingKeys.FaviconUrl] = model.FaviconUrl;

        await _settingService.SetManyAsync(settings, userName);
        await _auditService.LogAsync(AuditActions.UpdateSettings, "SystemSetting");

        TempData["Success"] = _localizer["Settings_Saved"].Value;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [HasPermission(PermissionCodes.SettingsEdit)]
    public async Task<IActionResult> TestSmtp()
    {
        var all = await _settingService.GetAllAsync();
        var host = all.GetValueOrDefault(SettingKeys.SmtpHost);
        var fromEmail = all.GetValueOrDefault(SettingKeys.SmtpFromEmail);

        if (string.IsNullOrEmpty(host) || string.IsNullOrEmpty(fromEmail))
        {
            TempData["Error"] = _localizer["Settings_SmtpNotConfigured"].Value;
            return RedirectToAction(nameof(Index));
        }

        try
        {
            using var client = new System.Net.Mail.SmtpClient(host)
            {
                Port = int.TryParse(all.GetValueOrDefault(SettingKeys.SmtpPort), out var p) ? p : 587,
                EnableSsl = all.GetValueOrDefault(SettingKeys.SmtpUseSsl) == "true",
            };

            var username = all.GetValueOrDefault(SettingKeys.SmtpUsername);
            var password = all.GetValueOrDefault(SettingKeys.SmtpPassword);
            if (!string.IsNullOrEmpty(username))
                client.Credentials = new System.Net.NetworkCredential(username, password);

            var fromName = all.GetValueOrDefault(SettingKeys.SmtpFromName) ?? "VPCP Portal";
            var msg = new System.Net.Mail.MailMessage(
                new System.Net.Mail.MailAddress(fromEmail, fromName),
                new System.Net.Mail.MailAddress(fromEmail))
            {
                Subject = "[VPCP Portal] Email kiểm tra SMTP",
                Body = "Nếu bạn nhận được email này, cấu hình SMTP đã hoạt động chính xác.",
                IsBodyHtml = false
            };

            await client.SendMailAsync(msg);
            await _auditService.LogAsync(AuditActions.TestSmtp, "SystemSetting", null,
                newValues: new { FromEmail = fromEmail, Host = host });
            TempData["Success"] = _localizer["Settings_SmtpTestOK", fromEmail].Value;
        }
        catch (Exception ex)
        {
            TempData["Error"] = $"{_localizer["Settings_SmtpTestFailed"].Value}: {ex.Message}";
        }

        return RedirectToAction(nameof(Index));
    }

    private async Task<string?> SaveUploadAsync(IFormFile file, string prefix)
    {
        var allowedExts = new[] { ".png", ".jpg", ".jpeg", ".gif", ".svg", ".ico", ".webp" };
        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (!allowedExts.Contains(ext))
            return null;

        var uploadsDir = Path.Combine(_env.WebRootPath, "uploads");
        Directory.CreateDirectory(uploadsDir);

        var fileName = $"{prefix}_{DateTime.Now:yyyyMMddHHmmss}{ext}";
        var filePath = Path.Combine(uploadsDir, fileName);

        await using var stream = new FileStream(filePath, FileMode.Create);
        await file.CopyToAsync(stream);

        return $"/uploads/{fileName}";
    }

    /// <summary>
    /// Save favicon file. If PNG/JPG uploaded, auto-convert to ICO format.
    /// </summary>
    private async Task<string?> SaveFaviconAsync(IFormFile file)
    {
        var allowedExts = new[] { ".png", ".jpg", ".jpeg", ".ico" };
        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (!allowedExts.Contains(ext))
            return null;

        var uploadsDir = Path.Combine(_env.WebRootPath, "uploads");
        Directory.CreateDirectory(uploadsDir);

        // If already ICO, save directly
        if (ext == ".ico")
        {
            var icoName = $"favicon_{DateTime.Now:yyyyMMddHHmmss}.ico";
            var icoPath = Path.Combine(uploadsDir, icoName);
            await using var stream = new FileStream(icoPath, FileMode.Create);
            await file.CopyToAsync(stream);
            return $"/uploads/{icoName}";
        }

        // Convert PNG/JPG → ICO using SixLabors.ImageSharp (already referenced via QuestPDF)
        using var ms = new MemoryStream();
        await file.CopyToAsync(ms);
        ms.Position = 0;

        using var image = SixLabors.ImageSharp.Image.Load(ms);

        // Resize to 32x32 (standard favicon size)
        image.Mutate(x => x.Resize(32, 32));

        // Convert to PNG bytes first
        using var pngStream = new MemoryStream();
        await image.SaveAsync(pngStream, new PngEncoder());
        var pngBytes = pngStream.ToArray();

        // Build ICO file format manually
        // ICO header: 6 bytes + 1 entry (16 bytes) + PNG data
        var icoFileName = $"favicon_{DateTime.Now:yyyyMMddHHmmss}.ico";
        var icoFilePath = Path.Combine(uploadsDir, icoFileName);

        await using var icoStream = new FileStream(icoFilePath, FileMode.Create);
        using var writer = new BinaryWriter(icoStream);

        // ICO Header
        writer.Write((short)0);      // Reserved
        writer.Write((short)1);      // Type: 1 = ICO
        writer.Write((short)1);      // Number of images

        // ICO Directory Entry
        writer.Write((byte)32);      // Width
        writer.Write((byte)32);      // Height
        writer.Write((byte)0);       // Color palette
        writer.Write((byte)0);       // Reserved
        writer.Write((short)1);      // Color planes
        writer.Write((short)32);     // Bits per pixel
        writer.Write(pngBytes.Length); // Size of image data
        writer.Write(22);            // Offset to image data (6 + 16 = 22)

        // Image data (PNG)
        writer.Write(pngBytes);

        return $"/uploads/{icoFileName}";
    }
}
