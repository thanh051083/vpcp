namespace VPCP.Core.Entities;

/// <summary>
/// Represents a granular permission that can be assigned to roles.
/// Permissions are system-wide (defined by VPCP).
/// </summary>
public class Permission : BaseEntity
{
    public string Code { get; set; } = default!;       // e.g. "Users.Create", "Users.View"
    public string Name { get; set; } = default!;       // Display name
    public string? Description { get; set; }
    public string Module { get; set; } = default!;     // e.g. "Users", "Groups", "Settings"
    public int DisplayOrder { get; set; }

    // Navigation
    public ICollection<AppRolePermission> RolePermissions { get; set; } = new List<AppRolePermission>();
}
