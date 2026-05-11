namespace VPCP.Core.Entities;

/// <summary>
/// Audit log for tracking all significant actions in the system.
/// </summary>
public class AuditLog
{
    public long Id { get; set; }
    public int? UserId { get; set; }
    public string? UserName { get; set; }
    public int? TenantId { get; set; }
    public string Action { get; set; } = default!;          // e.g. "Login", "CreateUser", "UpdateRole"
    public string? EntityType { get; set; }                  // e.g. "AppUser", "Tenant"
    public string? EntityId { get; set; }
    public string? OldValues { get; set; }                   // JSON
    public string? NewValues { get; set; }                   // JSON
    public string? IpAddress { get; set; }
    public string? UserAgent { get; set; }
    public DateTime Timestamp { get; set; } = DateTime.Now;
}
