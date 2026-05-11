namespace VPCP.Core.Entities.Legacy;

public class McKhachhang
{
    public int MAKH { get; set; }
    public int MACHUTRAM { get; set; }
    public string? TENKHACHHANG { get; set; }
    public int? MAKHACHHANG { get; set; }
    public int? MATRAM { get; set; }
    public bool? ISSYNC { get; set; }
    public bool? SYSCCHENGE { get; set; }
    public string? DIACHI { get; set; }

    // Navigation
    public Tenant Tenant { get; set; } = null!;
    public ICollection<McDathang> DathangList { get; set; } = new List<McDathang>();
}
