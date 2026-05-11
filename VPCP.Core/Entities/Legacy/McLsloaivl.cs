namespace VPCP.Core.Entities.Legacy;

public class McLsloaivl
{
    public int MALOAIVL { get; set; }
    public string? TENLOAIVL { get; set; }
    public bool? COPHAIPHUGIA { get; set; }

    // Navigation
    public ICollection<McLscuavl> LscuavlList { get; set; } = new List<McLscuavl>();
}
