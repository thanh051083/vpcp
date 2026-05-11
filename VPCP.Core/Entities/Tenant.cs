using VPCP.Core.Entities.Legacy;

namespace VPCP.Core.Entities;

/// <summary>
/// Represents a tenant (customer of VPCP).
/// All tenant-scoped data is filtered by TenantId.
/// </summary>
public class Tenant : BaseEntityInt
{
    public string Name { get; set; } = default!;
    public string Code { get; set; } = default!; // Unique short code, e.g. "ACME"
    public string? Description { get; set; }
    public string? LogoUrl { get; set; }
    public string? ContactEmail { get; set; }
    public string? ContactPhone { get; set; }
    public string? Address { get; set; }
    public bool IsActive { get; set; } = true;

    // Navigation
    public ICollection<AppUser> Users { get; set; } = new List<AppUser>();
    public ICollection<AppGroup> Groups { get; set; } = new List<AppGroup>();
    public ICollection<AppRole> Roles { get; set; } = new List<AppRole>();
    public ICollection<TenantPermission> TenantPermissions { get; set; } = new List<TenantPermission>();

    // Legacy navigation (MACHUTRAM FK)
    public ICollection<McTramtron> TramtronList { get; set; } = new List<McTramtron>();
    public ICollection<McXe> XeList { get; set; } = new List<McXe>();
    public ICollection<McKhachhang> KhachhangList { get; set; } = new List<McKhachhang>();
}
