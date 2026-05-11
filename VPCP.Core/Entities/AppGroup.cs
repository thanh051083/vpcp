namespace VPCP.Core.Entities;

/// <summary>
/// Group of users within a tenant. Groups can be assigned roles.
/// </summary>
public class AppGroup : BaseEntity
{
    public string Name { get; set; } = default!;
    public string? Description { get; set; }
    public int? TenantId { get; set; }

    // Navigation
    public Tenant? Tenant { get; set; }
    public ICollection<AppUserGroup> UserGroups { get; set; } = new List<AppUserGroup>();
    public ICollection<AppGroupRole> GroupRoles { get; set; } = new List<AppGroupRole>();
}
