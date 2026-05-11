namespace VPCP.Core.Entities.Legacy;

public class McDuan
{
    public int MADUAN { get; set; }
    public string? TENDUAN { get; set; }
    public string? DIADIEMXD { get; set; }
    public string? TENHANGMUC { get; set; }
    public int? MATRAM { get; set; }
    public int? MADA { get; set; }
    public bool? ISSYNC { get; set; }
    public bool? SYSCCHENGE { get; set; }

    // Navigation
    public ICollection<McDathang> DathangList { get; set; } = new List<McDathang>();
}
