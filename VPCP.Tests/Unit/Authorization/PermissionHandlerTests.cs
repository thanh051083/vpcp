using System.Security.Claims;
using VPCP.Core.Constants;
using VPCP.Core.Interfaces;
using VPCP.Infrastructure.Authorization;
using FluentAssertions;
using Microsoft.AspNetCore.Authorization;
using Moq;

namespace VPCP.Tests.Unit.Authorization;

public class PermissionHandlerTests
{
    [Fact]
    public async Task Succeeds_When_User_Has_Permission()
    {
        var userId = 1;
        var permService = new Mock<IPermissionService>();
        permService.Setup(s => s.HasPermissionAsync(userId, PermissionCodes.UsersView))
            .ReturnsAsync(true);

        var handler = new PermissionHandler(permService.Object);
        var requirement = new PermissionRequirement(PermissionCodes.UsersView);

        var claims = new[] { new Claim(ClaimTypes.NameIdentifier, userId.ToString()) };
        var identity = new ClaimsIdentity(claims, "Test");
        var principal = new ClaimsPrincipal(identity);

        var context = new AuthorizationHandlerContext(
            new[] { requirement }, principal, null);

        await handler.HandleAsync(context);

        context.HasSucceeded.Should().BeTrue();
    }

    [Fact]
    public async Task Fails_When_User_Lacks_Permission()
    {
        var userId = 2;
        var permService = new Mock<IPermissionService>();
        permService.Setup(s => s.HasPermissionAsync(userId, PermissionCodes.TenantsDelete))
            .ReturnsAsync(false);

        var handler = new PermissionHandler(permService.Object);
        var requirement = new PermissionRequirement(PermissionCodes.TenantsDelete);

        var claims = new[] { new Claim(ClaimTypes.NameIdentifier, userId.ToString()) };
        var identity = new ClaimsIdentity(claims, "Test");
        var principal = new ClaimsPrincipal(identity);

        var context = new AuthorizationHandlerContext(
            new[] { requirement }, principal, null);

        await handler.HandleAsync(context);

        context.HasSucceeded.Should().BeFalse();
    }

    [Fact]
    public async Task Fails_For_Anonymous_User()
    {
        var permService = new Mock<IPermissionService>();
        var handler = new PermissionHandler(permService.Object);
        var requirement = new PermissionRequirement(PermissionCodes.UsersView);

        // No NameIdentifier claim
        var identity = new ClaimsIdentity();
        var principal = new ClaimsPrincipal(identity);

        var context = new AuthorizationHandlerContext(
            new[] { requirement }, principal, null);

        await handler.HandleAsync(context);

        context.HasSucceeded.Should().BeFalse();
    }
}

public class PermissionPolicyProviderTests
{
    [Fact]
    public async Task Returns_Policy_For_Permission_Prefix()
    {
        var options = Microsoft.Extensions.Options.Options.Create(new AuthorizationOptions());
        var provider = new PermissionPolicyProvider(options);

        var policy = await provider.GetPolicyAsync("Permission_Users.Create");

        policy.Should().NotBeNull();
        policy!.Requirements.Should().Contain(r => r is PermissionRequirement);
    }

    [Fact]
    public async Task Returns_Null_For_Unknown_Policy()
    {
        var options = Microsoft.Extensions.Options.Options.Create(new AuthorizationOptions());
        var provider = new PermissionPolicyProvider(options);

        var policy = await provider.GetPolicyAsync("SomeOtherPolicy");

        policy.Should().BeNull();
    }
}
