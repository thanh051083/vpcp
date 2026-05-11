namespace VPCP.Core.Entities;

/// <summary>
/// Base entity with int primary key (auto-increment).
/// Used for entities that need integer identity keys (e.g. Tenant).
/// </summary>
public abstract class BaseEntityInt
{
    public int Id { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public string? CreatedBy { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public string? UpdatedBy { get; set; }
    public bool IsDeleted { get; set; }
}
