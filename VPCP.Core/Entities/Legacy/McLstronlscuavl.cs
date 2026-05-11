namespace VPCP.Core.Entities.Legacy;

public class McLstronlscuavl
{
    public int STTLSTRON { get; set; }
    public int MACUAVL { get; set; }
    public float? SOLUONGTHUCTE { get; set; }
    public float? SOLUONGDM { get; set; }
    public float? DOAM { get; set; }
    public float? DOSOI { get; set; }
    public float? BUSOI { get; set; }

    // Navigation
    public McLstron Lstron { get; set; } = null!;
    public McLscuavl Lscuavl { get; set; } = null!;
}
