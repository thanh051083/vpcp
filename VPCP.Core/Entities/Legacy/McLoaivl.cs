namespace VPCP.Core.Entities.Legacy;

public class McLoaivl
{
    public int MALOAIVL { get; set; }
    public string? TENLOAIVL { get; set; }
    public bool? COPHAIPHUGIA { get; set; }

    // Navigation
    public ICollection<McCuavl> CuavlList { get; set; } = new List<McCuavl>();
}
