namespace VPCP.Core.Entities.Legacy;

public class McLschitietmetronlscuavl
{
    public int MACHITIETMETRON { get; set; }
    public int MACUAVL { get; set; }
    public float? SOLUONG { get; set; }
    public float? SOLUONGT { get; set; }
    public float? SOLUONGCP { get; set; }

    // Navigation
    public McLschitietmetron Lschitietmetron { get; set; } = null!;
    public McLscuavl Lscuavl { get; set; } = null!;
}
