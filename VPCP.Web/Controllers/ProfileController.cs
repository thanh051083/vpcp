using VPCP.Core.Constants;
using VPCP.Core.Entities;
using VPCP.Core.Interfaces;
using VPCP.Web.Models;
using VPCP.Web.Resources;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;

namespace VPCP.Web.Controllers;

[Authorize]
public class ProfileController : Controller
{
    private readonly UserManager<AppUser> _userManager;
    private readonly ITenantContext _tenantContext;
    private readonly IAuditService _auditService;
    private readonly SignInManager<AppUser> _signInManager;
    private readonly IStringLocalizer<SharedResources> _localizer;

    public ProfileController(UserManager<AppUser> userManager,
        ITenantContext tenantContext, IAuditService auditService,
        SignInManager<AppUser> signInManager,
        IStringLocalizer<SharedResources> localizer)
    {
        _userManager = userManager;
        _tenantContext = tenantContext;
        _auditService = auditService;
        _signInManager = signInManager;
        _localizer = localizer;
    }

    public async Task<IActionResult> Index()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return RedirectToAction("Login", "Account");

        var roles = await _userManager.GetRolesAsync(user);

        return View(new ProfileViewModel
        {
            FullName = user.FullName,
            Email = user.Email!,
            PhoneNumber = user.PhoneNumber,
            AvatarUrl = user.AvatarUrl,
            TenantName = _tenantContext.TenantName ?? "VPCP (Hệ thống)",
            RoleName = roles.FirstOrDefault() ?? "Chưa gán vai trò",
            PreferredCulture = user.PreferredCulture
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Index(ProfileViewModel model)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return RedirectToAction("Login", "Account");

        if (!ModelState.IsValid)
        {
            // Re-populate read-only fields before returning the view
            var roles = await _userManager.GetRolesAsync(user);
            model.Email = user.Email!;
            model.TenantName = _tenantContext.TenantName ?? "VPCP (Hệ thống)";
            model.RoleName = roles.FirstOrDefault() ?? "Chưa gán vai trò";
            return View(model);
        }

        user.FullName = model.FullName;
        user.PhoneNumber = model.PhoneNumber;
        user.UpdatedAt = DateTime.Now;

        await _userManager.UpdateAsync(user);
        await _auditService.LogAsync(AuditActions.UpdateProfile, "AppUser", user.Id.ToString());

        TempData["Success"] = _localizer["Profile_UpdatedOK"].Value;
        return RedirectToAction(nameof(Index));
    }

    public IActionResult ChangePassword()
    {
        return View(new ChangePasswordViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangePassword(ChangePasswordViewModel model)
    {
        if (!ModelState.IsValid) return View(model);

        var user = await _userManager.GetUserAsync(User);
        if (user == null) return RedirectToAction("Login", "Account");

        var result = await _userManager.ChangePasswordAsync(user, model.CurrentPassword, model.NewPassword);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
                ModelState.AddModelError("", error.Description);
            return View(model);
        }

        await _auditService.LogAsync(AuditActions.ChangePassword, "AppUser", user.Id.ToString());

        TempData["Success"] = _localizer["Profile_PasswordChangedOK"].Value;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveLanguage(string preferredCulture)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return RedirectToAction("Login", "Account");

        // Allowlist validation — reject arbitrary values (I18N per-request security)
        var allowedCultures = new[] { "vi-VN", "en-US" };
        if (!allowedCultures.Contains(preferredCulture))
            preferredCulture = "vi-VN";

        user.PreferredCulture = preferredCulture;
        user.UpdatedAt = DateTime.Now;
        await _userManager.UpdateAsync(user);

        // Invalidate security stamp — forces re-login on other devices (I18N-04)
        // NOTE: does NOT call SignOutAsync here — user stays logged in to see the banner (Pitfall 4)
        await _userManager.UpdateSecurityStampAsync(user);

        await _auditService.LogAsync(AuditActions.ChangeLanguage, "AppUser", user.Id.ToString());

        TempData["LanguageChanged"] = true;
        return RedirectToAction(nameof(Index));
    }
}
