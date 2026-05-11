namespace VPCP.Core.Entities.Legacy;

public class McLschitietmetron
{
    public int MACHITIETMETRON { get; set; }
    public int STTLSTRON { get; set; }
    public float? M3METRON { get; set; }
    public int? SOTTMETRON { get; set; }

    // Navigation
    public McLstron Lstron { get; set; } = null!;
    public ICollection<McLschitietmetronlscuavl> LschitietmetronlscuavlList { get; set; } = new List<McLschitietmetronlscuavl>();
}
