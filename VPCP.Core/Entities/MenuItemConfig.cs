namespace VPCP.Core.Entities;

public class MenuItemConfig : BaseEntityInt
{
    public string MenuKey { get; set; } = "";
    public string? ParentMenuKey { get; set; }
    public int Order { get; set; }
    public bool IsHidden { get; set; }
    public bool IsGroup { get; set; }
    public string? Icon { get; set; }
    public string? DisplayName { get; set; }
}
