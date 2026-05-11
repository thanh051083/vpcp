namespace VPCP.Core.Entities.Legacy;

public class McLstron
{
    public int STTLSTRON { get; set; }
    public int MALSTRON { get; set; }
    public int MATRAM { get; set; }
    public string? BIENSO { get; set; }
    public int? STTLSDATHANG { get; set; }
    public int? SOPHIEU { get; set; }
    public DateTime? NGAYTRON { get; set; }
    public DateTime? GIOBATDAU { get; set; }
    public DateTime? GIOXONG { get; set; }
    public string? TENMACBETONG { get; set; }
    public int? CUONGDO { get; set; }
    public int? COTLIEUMAX { get; set; }
    public string? DOSUT { get; set; }
    public string? TENLAIXE { get; set; }
    public int? CUONGDOMAC { get; set; }
    public int? COTLIEUMAXMAC { get; set; }
    public string? DOSUTMAXMAC { get; set; }
    public string? USERNAME { get; set; }
    public bool? USE_PUM { get; set; }
    public int? SOPHIEUTHANG { get; set; }
    public double? GIA_XETRON { get; set; }
    public int? MUC_KM { get; set; }
    public double? GIA_METRON { get; set; }

    // Navigation
    public McLsdathang? Lsdathang { get; set; }
    public ICollection<McLschitietmetron> LschitietmetronList { get; set; } = new List<McLschitietmetron>();
    public ICollection<McLstronlscuavl> LstronlscuavlList { get; set; } = new List<McLstronlscuavl>();
}
