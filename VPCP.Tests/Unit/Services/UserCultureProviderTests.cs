using VPCP.Web.Services;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Localization;
using System.Security.Claims;

namespace VPCP.Tests.Unit.Services;

public class UserCultureProviderTests
{
    private static HttpContext MakeHttpContext(string? cultureClaim = null)
    {
        var httpContext = new DefaultHttpContext();
        if (cultureClaim != null)
        {
            var identity = new ClaimsIdentity(new[]
            {
                new Claim("preferred_culture", cultureClaim)
            }, "Test");
            httpContext.User = new ClaimsPrincipal(identity);
        }
        // If cultureClaim is null, User remains the default unauthenticated principal
        return httpContext;
    }

    [Fact]
    public async Task ReturnsEnUS_WhenClaimIsEnUS()
    {
        var provider = new UserCultureProvider();
        var ctx = MakeHttpContext("en-US");
        var result = await provider.DetermineProviderCultureResult(ctx);
        result.Should().NotBeNull();
        result!.Cultures.First().Value.Should().Be("en-US");
    }

    [Fact]
    public async Task ReturnsViVN_WhenClaimIsViVN()
    {
        var provider = new UserCultureProvider();
        var ctx = MakeHttpContext("vi-VN");
        var result = await provider.DetermineProviderCultureResult(ctx);
        result.Should().NotBeNull();
        result!.Cultures.First().Value.Should().Be("vi-VN");
    }

    [Fact]
    public async Task ReturnsNull_WhenNoCultureClaim()
    {
        var provider = new UserCultureProvider();
        var ctx = MakeHttpContext(cultureClaim: null);
        var result = await provider.DetermineProviderCultureResult(ctx);
        result.Should().BeNull();
    }

    [Fact]
    public async Task ReturnsNull_WhenUnauthenticated()
    {
        var provider = new UserCultureProvider();
        var ctx = new DefaultHttpContext(); // No claims at all
        var result = await provider.DetermineProviderCultureResult(ctx);
        result.Should().BeNull();
    }
}
