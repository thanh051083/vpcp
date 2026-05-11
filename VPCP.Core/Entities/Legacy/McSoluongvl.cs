namespace VPCP.Core.Entities.Legacy;

public class McSoluongvl
{
    public int MAMACBETONG { get; set; }
    public int MACUAVL { get; set; }
    public float? SOLUONG { get; set; }
    public string? TENCUAVL { get; set; }
    public int? MALOAIPG { get; set; }

    // Navigation
    public McMacbetong Macbetong { get; set; } = null!;
    public McCuavl Cuavl { get; set; } = null!;
}
