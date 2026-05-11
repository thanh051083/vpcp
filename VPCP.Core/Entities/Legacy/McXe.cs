namespace VPCP.Core.Entities.Legacy;

public class McXe
{
    public int MAXE { get; set; }
    public int? MATRAM { get; set; }
    public int? MACHUTRAM { get; set; }
    public string? BIENSO { get; set; }
    public string? TENLAIXE { get; set; }
    public int? MABX { get; set; }
    public bool? ISSYNC { get; set; }
    public bool? SYSCCHENGE { get; set; }

    // Navigation
    public McTramtron? Tramtron { get; set; }
    public Tenant? Tenant { get; set; }
}
