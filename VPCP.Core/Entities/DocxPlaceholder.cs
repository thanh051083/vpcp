namespace VPCP.Core.Entities;

public class DocxPlaceholder : BaseEntityInt
{
    public string FieldName { get; set; } = "";        // e.g. "ten_khach_hang"; unique per DB index
    public string Description { get; set; } = "";      // Vietnamese: "Tên khách hàng đặt hàng"
    public string DataSource { get; set; } = "";       // e.g. "McLsdathang.TENKHACHHANG"
    public string? FormatHint { get; set; }            // e.g. "dd/MM/yyyy", "N2", "text", "int"
    public bool IsCollection { get; set; }             // true = row-level field in DanhSachCua/DanhSachMe loop
}
