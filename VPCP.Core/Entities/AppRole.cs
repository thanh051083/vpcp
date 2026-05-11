using Microsoft.AspNetCore.Identity;

namespace VPCP.Core.Entities;

/// <summary>
/// Application role - scoped to a Tenant.
/// VPCP system roles have TenantId = null.
/// </summary>
public class AppRole : IdentityRole<int>
{
    public string? Description { get; set; }
    public int? TenantId { get; set; }
    public bool IsSystemRole { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;

    // Navigation
    public Tenant? Tenant { get; set; }
    public ICollection<AppRolePermission> RolePermissions { get; set; } = new List<AppRolePermission>();
}
