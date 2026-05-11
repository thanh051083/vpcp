namespace VPCP.Core.Entities.Legacy;

public class McDathangtramtron
{
    public int MATRAM { get; set; }
    public int MADATHANG { get; set; }
    public float? SOLUONG { get; set; }

    // Navigation
    public McTramtron Tramtron { get; set; } = null!;
    public McDathang Dathang { get; set; } = null!;
}
