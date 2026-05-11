namespace VPCP.Core.Entities;

/// <summary>
/// Many-to-many: Group ↔ Role
/// </summary>
public class AppGroupRole
{
    public Guid GroupId { get; set; }
    public int RoleId { get; set; }
    public DateTime AssignedAt { get; set; } = DateTime.Now;

    public AppGroup Group { get; set; } = default!;
    public AppRole Role { get; set; } = default!;
}
