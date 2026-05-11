using Microsoft.AspNetCore.Localization;
using System.Security.Claims;

namespace VPCP.Web.Services;

/// <summary>
/// Reads the "preferred_culture" claim baked at login time and sets the request culture.
/// Returns null (falls through to default "vi-VN") for unauthenticated requests or users
/// without a culture claim.
/// </summary>
public class UserCultureProvider : IRequestCultureProvider
{
    public Task<ProviderCultureResult?> DetermineProviderCultureResult(HttpContext httpContext)
    {
        var cultureName = httpContext.User.FindFirstValue("preferred_culture");

        if (string.IsNullOrEmpty(cultureName))
            return Task.FromResult<ProviderCultureResult?>(null); // fall through to default

        return Task.FromResult<ProviderCultureResult?>(
            new ProviderCultureResult(cultureName));
    }
}
