namespace VPCP.Core.Entities.Legacy;

public class McLsdathang
{
    public int STT { get; set; }
    public int? MADATHANG { get; set; }
    public float? METKHOIDATHANG { get; set; }
    public DateTime? NGAYDATHANG { get; set; }
    public int? TONGSOPHIEU { get; set; }
    public float? METKHOITICHLUY { get; set; }
    public string? TENKHACHHANG { get; set; }
    public string? TENDUAN { get; set; }
    public string? DIADIEMXD { get; set; }
    public string? TENHANGMUC { get; set; }
    public string? DIACHI { get; set; }

    // Navigation
    public ICollection<McLstron> LstronList { get; set; } = new List<McLstron>();
}
