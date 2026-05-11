namespace VPCP.Core.Constants;

public static class SystemRoles
{
    /// <summary>
    /// VPCP system administrator. Full access to everything.
    /// Cannot be deleted.
    /// </summary>
    public const string SuperAdmin = "SuperAdmin";

    /// <summary>
    /// Tenant administrator. When assigned to a user in a tenant,
    /// grants full access within that tenant's scope (limited by
    /// the permissions SuperAdmin has granted to the tenant).
    /// Cannot be deleted.
    /// </summary>
    public const string TenantAdmin = "TenantAdmin";
}
