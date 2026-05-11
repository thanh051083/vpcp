namespace VPCP.Core.Entities.Legacy;

public class McLscuavl
{
    public int MACUAVL { get; set; }
    public int? MATRAM { get; set; }
    public int? MALOAIVL { get; set; }
    public string? TENCUAVL { get; set; }

    // Navigation
    public McLsloaivl? Lsloaivl { get; set; }
    public ICollection<McLstronlscuavl> LstronlscuavlList { get; set; } = new List<McLstronlscuavl>();
    public ICollection<McLschitietmetronlscuavl> LschitietmetronlscuavlList { get; set; } = new List<McLschitietmetronlscuavl>();
}
