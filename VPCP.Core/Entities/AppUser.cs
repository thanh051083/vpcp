using Microsoft.AspNetCore.Identity;

namespace VPCP.Core.Entities;

/// <summary>
/// Application user extending ASP.NET Core Identity.
/// Users belong to a single Tenant (nullable for VPCP super-admins).
/// </summary>
public class AppUser : IdentityUser<int>
{
    public string FullName { get; set; } = default!;
    public string? AvatarUrl { get; set; }
    public int? TenantId { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public string? CreatedBy { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public string? UpdatedBy { get; set; }
    public DateTime? LastLoginAt { get; set; }
    public string? PreferredCulture { get; set; }  // "vi-VN" or "en-US", nullable — set at language save, read at login

    // Navigation
    public Tenant? Tenant { get; set; }
    public ICollection<AppUserGroup> UserGroups { get; set; } = new List<AppUserGroup>();
}
