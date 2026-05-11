namespace VPCP.Core.Entities.Legacy;

public class McDathang
{
    public int MADATHANG { get; set; }
    public int? MAKH { get; set; }
    public float? METKHOIDATHANG { get; set; }
    public DateTime? NGAYDATHANG { get; set; }
    public int? TONGSOPHIEU { get; set; }
    public float? METKHOITICHLUY { get; set; }
    public int? MADUAN { get; set; }
    public int? MATRAM { get; set; }
    public int? MADH { get; set; }
    public bool? ISSYNC { get; set; }
    public bool? SYSCCHENGE { get; set; }
    public int? MAMACBETONG { get; set; }
    public bool? HOATDONG { get; set; }

    // Navigation
    public McKhachhang? Khachhang { get; set; }
    public McDuan? Duan { get; set; }
    public ICollection<McDathangtramtron> DathangtramtronList { get; set; } = new List<McDathangtramtron>();
}
