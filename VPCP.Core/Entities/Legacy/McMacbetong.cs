namespace VPCP.Core.Entities.Legacy;

public class McMacbetong
{
    public int MAMACBETONG { get; set; }
    public int MATRAM { get; set; }
    public string? TENMACBETONG { get; set; }
    public int? CUONGDO { get; set; }
    public int? COTLIEUMAX { get; set; }
    public string? DOSUT { get; set; }
    public int? MAMACBT { get; set; }
    public bool? ISSYNC { get; set; }
    public bool? SYSCCHENGE { get; set; }
    public double? DONGIA { get; set; }

    // Navigation
    public McTramtron Tramtron { get; set; } = null!;
    public ICollection<McSoluongvl> SoluongvlList { get; set; } = new List<McSoluongvl>();
}
