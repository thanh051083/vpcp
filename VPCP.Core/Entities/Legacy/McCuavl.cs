namespace VPCP.Core.Entities.Legacy;

public class McCuavl
{
    public int MACUAVL { get; set; }
    public int STTCUAVL { get; set; }
    public int MATRAM { get; set; }
    public int? MALOAIVL { get; set; }
    public string? TENCUAVL { get; set; }
    public double? HESOCHUYEN { get; set; }
    public string? DONVITINH { get; set; }

    // Navigation
    public McTramtron Tramtron { get; set; } = null!;
    public McLoaivl? Loaivl { get; set; }
    public ICollection<McSoluongvl> SoluongvlList { get; set; } = new List<McSoluongvl>();
}
