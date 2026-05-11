using VPCP.Core.Constants;
using VPCP.Core.Entities;
using VPCP.Core.Interfaces;
using VPCP.Web.Models;
using VPCP.Web.Resources;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using System.Security.Claims;

namespace VPCP.Web.Controllers;

public class AccountController : Controller
{
    private readonly SignInManager<AppUser> _signInManager;
    private readonly UserManager<AppUser> _userManager;
    private readonly IAuditService _auditService;
    private readonly ILogger<AccountController> _logger;
    private readonly IStringLocalizer<SharedResources> _localizer;

    public AccountController(SignInManager<AppUser> signInManager,
        UserManager<AppUser> userManager, IAuditService auditService,
        ILogger<AccountController> logger,
        IStringLocalizer<SharedResources> localizer)
    {
        _signInManager = signInManager;
        _userManager = userManager;
        _auditService = auditService;
        _logger = logger;
        _localizer = localizer;
    }

    [HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
            return RedirectToAction("Index", "Dashboard");

        return View(new LoginViewModel { ReturnUrl = returnUrl });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid)
            return View(model);

        var user = await _userManager.FindByEmailAsync(model.Email);
        if (user == null || !user.IsActive)
        {
            await _auditService.LogAsync(AuditActions.LoginFailed, "AppUser", null,
                newValues: new { Email = model.Email, Reason = "User not found or inactive" });
            ModelState.AddModelError("", _localizer["Account_NotFoundOrInactive"].Value);
            return View(model);
        }

        // Check lockout BEFORE password validation (avoid timing oracle)
        if (await _userManager.IsLockedOutAsync(user))
        {
            await _auditService.LogAsync(AuditActions.AccountLockedOut, "AppUser", user.Id.ToString());
            _logger.LogWarning("User {Email} account locked out", model.Email);
            ModelState.AddModelError("", _localizer["Account_LockedOut"].Value);
            return View(model);
        }

        var passwordValid = await _userManager.CheckPasswordAsync(user, model.Password);
        if (!passwordValid)
        {
            await _userManager.AccessFailedAsync(user);
            await _auditService.LogAsync(AuditActions.LoginFailed, "AppUser", user.Id.ToString(),
                newValues: new { Email = model.Email, Reason = "Wrong password" });
            ModelState.AddModelError("", _localizer["Account_InvalidCredentials"].Value);
            return View(model);
        }

        // Successful login — reset lockout + bake preferred_culture claim into auth cookie
        await _userManager.ResetAccessFailedCountAsync(user);
        user.LastLoginAt = DateTime.Now;
        await _userManager.UpdateAsync(user);

        var claims = new List<Claim>
        {
            new Claim("preferred_culture", user.PreferredCulture ?? "vi-VN")
        };
        await _signInManager.SignInWithClaimsAsync(user, model.RememberMe, claims);

        await _auditService.LogAsync(AuditActions.Login, "AppUser", user.Id.ToString());
        _logger.LogInformation("User {Email} logged in", model.Email);

        if (!string.IsNullOrEmpty(model.ReturnUrl) && Url.IsLocalUrl(model.ReturnUrl))
            return Redirect(model.ReturnUrl);

        return RedirectToAction("Index", "Dashboard");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await _auditService.LogAsync(AuditActions.Logout, "AppUser");
        var userName = User.Identity?.Name;
        await _signInManager.SignOutAsync();
        _logger.LogInformation("User {User} logged out", userName);
        return RedirectToAction("Login");
    }

    public IActionResult AccessDenied()
    {
        return View();
    }
}
