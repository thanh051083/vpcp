using Microsoft.AspNetCore.Authorization;

namespace VPCP.Infrastructure.Authorization;

/// <summary>
/// Attribute to require a specific permission to access a controller/action.
/// Usage: [HasPermission("Users.Create")]
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
public class HasPermissionAttribute : AuthorizeAttribute
{
    public const string PolicyPrefix = "Permission_";

    public HasPermissionAttribute(string permission)
        : base(PolicyPrefix + permission)
    {
    }
}
