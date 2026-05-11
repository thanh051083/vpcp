namespace VPCP.Core.Models;

public class MenuItemViewModel
{
    public string MenuKey { get; set; } = "";
    public string? ParentMenuKey { get; set; }
    public int Order { get; set; }
    public bool IsHidden { get; set; }
    public string Icon { get; set; } = "";
    public string LocalizedNameKey { get; set; } = "";
    public string? Route { get; set; }
    public bool IsGroup { get; set; }
    public string? DisplayName { get; set; }
    // Multi-perm groups (e.g. System.NavGroup): visible when ANY permission in this list is held.
    // Empty = use MenuKey directly for permission check.
    public string[] RequiredPermissions { get; set; } = Array.Empty<string>();
    // true = also show when TenantContext.IsSuperAdmin (e.g. Dashboard.View / Hoat dong item)
    public bool ShowForSuperAdmin { get; set; }
}
