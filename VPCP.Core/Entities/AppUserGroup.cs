namespace VPCP.Core.Entities;

/// <summary>
/// Many-to-many: User ↔ Group
/// </summary>
public class AppUserGroup
{
    public int UserId { get; set; }
    public Guid GroupId { get; set; }
    public DateTime AssignedAt { get; set; } = DateTime.Now;

    public AppUser User { get; set; } = default!;
    public AppGroup Group { get; set; } = default!;
}
