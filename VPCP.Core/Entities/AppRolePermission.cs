namespace VPCP.Core.Entities;

/// <summary>
/// Many-to-many: Role ↔ Permission
/// </summary>
public class AppRolePermission
{
    public int RoleId { get; set; }
    public Guid PermissionId { get; set; }
    public DateTime AssignedAt { get; set; } = DateTime.Now;

    public AppRole Role { get; set; } = default!;
    public Permission Permission { get; set; } = default!;
}
