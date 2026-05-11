namespace VPCP.Core.Entities;

/// <summary>
/// Defines which permissions a tenant has access to.
/// SuperAdmin manages this. TenantAdmin can only use permissions from this pool.
/// </summary>
public class TenantPermission
{
    public int TenantId { get; set; }
    public Guid PermissionId { get; set; }
    public DateTime GrantedAt { get; set; } = DateTime.Now;
    public string? GrantedBy { get; set; }

    // Navigation
    public Tenant Tenant { get; set; } = default!;
    public Permission Permission { get; set; } = default!;
}
