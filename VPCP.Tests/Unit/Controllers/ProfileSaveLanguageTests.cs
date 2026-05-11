using VPCP.Core.Entities;
using VPCP.Core.Interfaces;
using VPCP.Web.Controllers;
using VPCP.Web.Resources;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.Extensions.Localization;
using Moq;
using System.Security.Claims;

namespace VPCP.Tests.Unit.Controllers;

/// <summary>
/// Tests for ProfileController.SaveLanguage:
/// - Valid culture (en-US) → written, stamp invalidated, TempData set, redirect to Index
/// - Valid culture (vi-VN) → same success path
/// - Invalid culture (fr-FR) → defaults to vi-VN, same success path
/// - Null user → redirect to Account/Login, no UpdateSecurityStampAsync
/// </summary>
public class ProfileSaveLanguageTests
{
    // ── Shared helpers ──

    private static TempDataDictionary MakeTempData()
        => new(new DefaultHttpContext(), Mock.Of<ITempDataProvider>());

    private static Mock<UserManager<AppUser>> MakeUserManager()
    {
        var store = new Mock<IUserStore<AppUser>>();
        var userManager = new Mock<UserManager<AppUser>>(
            store.Object,
            null!, null!, null!, null!, null!, null!, null!, null!);
        return userManager;
    }

    private static Mock<SignInManager<AppUser>> MakeSignInManager(Mock<UserManager<AppUser>> userManager)
    {
        var contextAccessor = new Mock<IHttpContextAccessor>();
        contextAccessor.Setup(x => x.HttpContext).Returns(new DefaultHttpContext());
        var claimsFactory = new Mock<IUserClaimsPrincipalFactory<AppUser>>();
        var signInManager = new Mock<SignInManager<AppUser>>(
            userManager.Object,
            contextAccessor.Object,
            claimsFactory.Object,
            null!, null!, null!, null!);
        return signInManager;
    }

    private static (ProfileController controller, Mock<UserManager<AppUser>> userManager) CreateController(
        AppUser? testUser = null)
    {
        var userManager = MakeUserManager();
        var signInManager = MakeSignInManager(userManager);
        var audit = new Mock<IAuditService>();
        var tenant = new Mock<ITenantContext>();
        var localizer = new Mock<IStringLocalizer<SharedResources>>();

        // Default setup: localizer returns key as value
        localizer.Setup(l => l[It.IsAny<string>()])
            .Returns((string key) => new LocalizedString(key, key));

        audit.Setup(a => a.LogAsync(
                It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(),
                It.IsAny<object>(), It.IsAny<object>()))
            .Returns(Task.CompletedTask);

        userManager.Setup(m => m.GetUserAsync(It.IsAny<ClaimsPrincipal>()))
            .ReturnsAsync(testUser);

        if (testUser != null)
        {
            userManager.Setup(m => m.UpdateAsync(It.IsAny<AppUser>()))
                .ReturnsAsync(IdentityResult.Success);
            userManager.Setup(m => m.UpdateSecurityStampAsync(It.IsAny<AppUser>()))
                .ReturnsAsync(IdentityResult.Success);
        }

        var controller = new ProfileController(
            userManager.Object, tenant.Object, audit.Object,
            signInManager.Object, localizer.Object);

        controller.TempData = MakeTempData();
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal() }
        };

        return (controller, userManager);
    }

    // ══════════════════════════════════════════════════════════════════════
    //  Valid cultures
    // ══════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task SaveLanguage_EnUS_WritesPreferredCultureAndRedirects()
    {
        var user = new AppUser { Id = 1, FullName = "Test", Email = "t@t.com" };
        var (controller, userManager) = CreateController(testUser: user);

        var result = await controller.SaveLanguage("en-US");

        // Culture saved on user entity
        user.PreferredCulture.Should().Be("en-US");

        // TempData["LanguageChanged"] set
        controller.TempData["LanguageChanged"].Should().NotBeNull();

        // Redirect to Index
        var redirect = result.Should().BeOfType<RedirectToActionResult>().Subject;
        redirect.ActionName.Should().Be("Index");

        // UpdateSecurityStampAsync called exactly once
        userManager.Verify(m => m.UpdateSecurityStampAsync(It.IsAny<AppUser>()), Times.Once);
    }

    [Fact]
    public async Task SaveLanguage_ViVN_WritesPreferredCultureAndRedirects()
    {
        var user = new AppUser { Id = 2, FullName = "Test2", Email = "t2@t.com", PreferredCulture = "en-US" };
        var (controller, userManager) = CreateController(testUser: user);

        var result = await controller.SaveLanguage("vi-VN");

        user.PreferredCulture.Should().Be("vi-VN");
        controller.TempData["LanguageChanged"].Should().NotBeNull();

        var redirect = result.Should().BeOfType<RedirectToActionResult>().Subject;
        redirect.ActionName.Should().Be("Index");

        userManager.Verify(m => m.UpdateSecurityStampAsync(It.IsAny<AppUser>()), Times.Once);
    }

    // ══════════════════════════════════════════════════════════════════════
    //  Invalid culture — defaults to vi-VN
    // ══════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task SaveLanguage_InvalidCulture_DefaultsToViVN()
    {
        var user = new AppUser { Id = 3, FullName = "Test3", Email = "t3@t.com" };
        var (controller, userManager) = CreateController(testUser: user);

        var result = await controller.SaveLanguage("fr-FR");

        // Allowlist rejects fr-FR and defaults to vi-VN
        user.PreferredCulture.Should().Be("vi-VN");

        // Still goes through the normal success path
        var redirect = result.Should().BeOfType<RedirectToActionResult>().Subject;
        redirect.ActionName.Should().Be("Index");

        // UpdateSecurityStampAsync still called
        userManager.Verify(m => m.UpdateSecurityStampAsync(It.IsAny<AppUser>()), Times.Once);
    }

    // ══════════════════════════════════════════════════════════════════════
    //  Null user — guard redirects to login
    // ══════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task SaveLanguage_NullUser_RedirectsToLogin_NoSecurityStampCall()
    {
        var (controller, userManager) = CreateController(testUser: null);

        var result = await controller.SaveLanguage("en-US");

        // Redirect to Account/Login
        var redirect = result.Should().BeOfType<RedirectToActionResult>().Subject;
        redirect.ActionName.Should().Be("Login");
        redirect.ControllerName.Should().Be("Account");

        // UpdateSecurityStampAsync must NOT have been called
        userManager.Verify(m => m.UpdateSecurityStampAsync(It.IsAny<AppUser>()), Times.Never);
    }
}
