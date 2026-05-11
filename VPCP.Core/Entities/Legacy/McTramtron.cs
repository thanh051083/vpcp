namespace VPCP.Core.Entities.Legacy;

public class McTramtron
{
    public int MATRAM { get; set; }
    public int? MACHUTRAM { get; set; }
    public string? CONGSUAT { get; set; }
    public string? SDT { get; set; }
    public string? TENTRAM { get; set; }
    public string? DIADIEM { get; set; }
    public bool? INPHIEUCP { get; set; }
    public bool? TONTAI { get; set; }
    public string? IPMAYTRAM { get; set; }
    public int? SOTRAM { get; set; }
    public DateTime? DATEINT1 { get; set; }
    public DateTime? DATEINT2 { get; set; }
    public bool? DAGHIDATE { get; set; }
    public int? KIEUDONGBO { get; set; }
    public bool? ISSYNC { get; set; }
    public int? STTLSTRON { get; set; }
    public int? STATUS { get; set; }
    public DateTime? STATUS_UPDATED_AT { get; set; }
    public string? KEYSEVER { get; set; }
    public bool? TRAMTRON { get; set; }
    public bool? DANHMUCMAC { get; set; }
    public bool? DANHMUCDM { get; set; }
    public bool? DANHMUCDH { get; set; }
    public int? KIEUDONGBOMAC { get; set; }

    // Navigation
    public Tenant? Tenant { get; set; }
    public ICollection<McCuavl> CuavlList { get; set; } = new List<McCuavl>();
    public ICollection<McDathangtramtron> DathangtramtronList { get; set; } = new List<McDathangtramtron>();
    public ICollection<McMacbetong> MacbetongList { get; set; } = new List<McMacbetong>();
    public ICollection<McXe> XeList { get; set; } = new List<McXe>();
}
