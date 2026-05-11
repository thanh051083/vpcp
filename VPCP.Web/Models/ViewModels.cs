using System.ComponentModel.DataAnnotations;

namespace VPCP.Web.Models;

public class LoginViewModel
{
    [Required(ErrorMessage = "Vui lòng nhập email")]
    [EmailAddress(ErrorMessage = "Email không hợp lệ")]
    public string Email { get; set; } = default!;

    [Required(ErrorMessage = "Vui lòng nhập mật khẩu")]
    [DataType(DataType.Password)]
    public string Password { get; set; } = default!;

    public bool RememberMe { get; set; }
    public string? ReturnUrl { get; set; }
}

public class ProfileViewModel
{
    [Required(ErrorMessage = "Vui lòng nhập họ và tên")]
    public string FullName { get; set; } = default!;

    [EmailAddress]
    public string Email { get; set; } = default!;

    [Phone]
    public string? PhoneNumber { get; set; }

    public string? AvatarUrl { get; set; }
    public string? TenantName { get; set; }
    public string? RoleName { get; set; }
    public string? PreferredCulture { get; set; }  // "vi-VN" or "en-US" — populated in Index GET
}

public class ChangePasswordViewModel
{
    [Required(ErrorMessage = "Vui lòng nhập mật khẩu hiện tại")]
    [DataType(DataType.Password)]
    public string CurrentPassword { get; set; } = default!;

    [Required(ErrorMessage = "Vui lòng nhập mật khẩu mới")]
    [DataType(DataType.Password)]
    [StringLength(100, MinimumLength = 8, ErrorMessage = "Mật khẩu tối thiểu 8 ký tự")]
    public string NewPassword { get; set; } = default!;

    [Required(ErrorMessage = "Vui lòng xác nhận mật khẩu")]
    [DataType(DataType.Password)]
    [Compare("NewPassword", ErrorMessage = "Mật khẩu xác nhận không khớp")]
    public string ConfirmPassword { get; set; } = default!;
}

public class TenantOption
{
    public int Id { get; set; }
    public string Name { get; set; } = default!;
    public bool Selected { get; set; }
}

public class UserViewModel
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập họ tên")]
    public string FullName { get; set; } = default!;

    [Required(ErrorMessage = "Vui lòng nhập email")]
    [EmailAddress(ErrorMessage = "Email không hợp lệ")]
    public string Email { get; set; } = default!;

    [Phone]
    public string? PhoneNumber { get; set; }

    public bool IsActive { get; set; } = true;

    [DataType(DataType.Password)]
    [StringLength(100, MinimumLength = 8, ErrorMessage = "Mật khẩu tối thiểu 8 ký tự")]
    public string? Password { get; set; }

    [DataType(DataType.Password)]
    [Compare("Password", ErrorMessage = "Mật khẩu xác nhận không khớp")]
    public string? ConfirmPassword { get; set; }

    // Tenant assignment (SuperAdmin only)
    public int? TenantId { get; set; }
    public string? TenantName { get; set; }

    public List<int> SelectedRoleIds { get; set; } = new();
    public List<Guid> SelectedGroupIds { get; set; } = new();

    // Dropdown data
    public List<RoleOption> AvailableRoles { get; set; } = new();
    public List<GroupOption> AvailableGroups { get; set; } = new();
    public List<TenantOption> AvailableTenants { get; set; } = new();

    // Display (list page)
    public List<string> RoleNames { get; set; } = new();
    public List<string> GroupNames { get; set; } = new();
    public bool CanDelete { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? LastLoginAt { get; set; }
}

public class RoleOption
{
    public int Id { get; set; }
    public string Name { get; set; } = default!;
    public bool Selected { get; set; }
}

public class GroupOption
{
    public Guid Id { get; set; }
    public string Name { get; set; } = default!;
    public bool Selected { get; set; }
}

public class RoleViewModel
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập tên vai trò")]
    public string Name { get; set; } = default!;

    public string? Description { get; set; }
    public bool IsSystemRole { get; set; }
    public string? TenantName { get; set; }

    public List<PermissionOption> AvailablePermissions { get; set; } = new();
    public List<Guid> SelectedPermissionIds { get; set; } = new();
}

public class PermissionOption
{
    public Guid Id { get; set; }
    public string Code { get; set; } = default!;
    public string Name { get; set; } = default!;
    public string Module { get; set; } = default!;
    public bool Selected { get; set; }
}

public class GroupViewModel
{
    public Guid Id { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập tên nhóm")]
    public string Name { get; set; } = default!;

    public string? Description { get; set; }

    // Tenant assignment (SuperAdmin only)
    public int? TenantId { get; set; }
    public string? TenantName { get; set; }

    public List<RoleOption> AvailableRoles { get; set; } = new();
    public List<TenantOption> AvailableTenants { get; set; } = new();
    public List<int> SelectedRoleIds { get; set; } = new();
    public int MemberCount { get; set; }
}

public class TenantViewModel
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập tên khách hàng")]
    public string Name { get; set; } = default!;

    [Required(ErrorMessage = "Vui lòng nhập mã")]
    [RegularExpression(@"^[A-Z0-9_]+$", ErrorMessage = "Mã phải là chữ hoa và số")]
    public string Code { get; set; } = default!;

    public string? Description { get; set; }
    public string? ContactEmail { get; set; }
    public string? ContactPhone { get; set; }
    public string? Address { get; set; }
    public bool IsActive { get; set; } = true;
    public int UserCount { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class AuditLogViewModel
{
    public long Id { get; set; }
    public string? UserName { get; set; }
    public string Action { get; set; } = default!;
    public string? EntityType { get; set; }
    public string? EntityId { get; set; }
    public string? IpAddress { get; set; }
    public int? TenantId { get; set; }
    public DateTime Timestamp { get; set; }
}

public class KhachHangViewModel
{
    public int MAKH { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập tên khách hàng")]
    public string TENKHACHHANG { get; set; } = default!;

    public string? DIACHI { get; set; }

    public int? MAKHACHHANG { get; set; }

    public int? MATRAM { get; set; }

    public int MACHUTRAM { get; set; }

    // Display — populated by controller for list view
    public string? TenTram { get; set; }
}

public class DuAnViewModel
{
    public int MADUAN { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập tên dự án")]
    public string TENDUAN { get; set; } = default!;

    public string? DIADIEMXD { get; set; }

    public string? TENHANGMUC { get; set; }

    public int? MADA { get; set; }

    public int? MATRAM { get; set; }

    // Display
    public string? TenTram { get; set; }
}

public class XeViewModel
{
    public int MAXE { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập biển số")]
    public string BIENSO { get; set; } = default!;

    public string? TENLAIXE { get; set; }

    public int? MABX { get; set; }

    public int? MATRAM { get; set; }

    public int MACHUTRAM { get; set; }

    // Display
    public string? TenTram { get; set; }
}

public class PhuGiaViewModel
{
    public int MAPG { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập tên phụ gia")]
    public string TENPG { get; set; } = default!;

    public int? MAPHUGIA { get; set; }

    public int? MATRAM { get; set; }

    // Display
    public string? TenTram { get; set; }
}

public class MacBeTongViewModel
{
    public int MAMACBETONG { get; set; }
    public int? MAMACBT { get; set; }
    public string? TENMACBETONG { get; set; }
    public int? CUONGDO { get; set; }
    public int? COTLIEUMAX { get; set; }
    public string? DOSUT { get; set; }
    public double? DONGIA { get; set; }
    public int MATRAM { get; set; }
    public string? TenTram { get; set; }

    /// <summary>
    /// Material quantities per gate: key = MACUAVL, value = SOLUONG.
    /// </summary>
    public Dictionary<int, float?> Quantities { get; set; } = new();

    /// <summary>
    /// Sum of SOLUONG across all McSoluongvl rows for this recipe.
    /// Face-value sum regardless of per-gate DONVITINH (UX-02 D-05 — 1 L nước ≈ 1 kg convention).
    /// NULL when the recipe has no McSoluongvl rows (renders as em-dash in the view).
    /// Computed on read — not persisted.
    /// </summary>
    public double? TongKhoiLuong { get; set; }
}

public class MacBeTongFormViewModel
{
    public int MAMACBETONG { get; set; }
    public int? MAMACBT { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập tên mác bê tông")]
    public string TENMACBETONG { get; set; } = default!;

    [Required(ErrorMessage = "Vui lòng nhập cường độ")]
    public int? CUONGDO { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập cốt liệu max")]
    public int? COTLIEUMAX { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập độ sụt")]
    public string? DOSUT { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập đơn giá")]
    public double? DONGIA { get; set; }
    public int MATRAM { get; set; }
    public string? TenTram { get; set; }

    /// <summary>
    /// Material quantities per gate: key = MACUAVL, value = SOLUONG.
    /// </summary>
    public Dictionary<int, float?> Quantities { get; set; } = new();

    /// <summary>
    /// Available gates for the current station with unit info.
    /// </summary>
    public List<GateInfo> Gates { get; set; } = new();

    public bool IsEdit => MAMACBETONG != 0;

    public class GateInfo
    {
        public int MACUAVL { get; set; }
        public string? TENCUAVL { get; set; }
        public string? DONVITINH { get; set; }
    }
}

public class DatHangViewModel
{
    public int MADATHANG { get; set; }
    public int? MADH { get; set; }
    public int? MAKH { get; set; }
    public string? TenKhachHang { get; set; }
    public int? MADUAN { get; set; }
    public string? TenDuAn { get; set; }
    public int? MAMACBETONG { get; set; }
    public string? TenMacBeTong { get; set; }
    public float? METKHOIDATHANG { get; set; }
    public DateTime? NGAYDATHANG { get; set; }
    public int? TONGSOPHIEU { get; set; }
    public float? METKHOITICHLUY { get; set; }
    /// <summary>
    /// Tiến độ đơn hàng: METKHOITICHLUY / METKHOIDATHANG * 100 (Option A per D-01).
    /// Null when METKHOIDATHANG is null or 0 (D-03) — view renders "—".
    /// NOT capped at 100 (D-02) — value of 102m is preserved for display.
    /// </summary>
    public decimal? TienDoPercent { get; set; }
    public bool? HOATDONG { get; set; }
    public int? MATRAM { get; set; }
    public string? TenTram { get; set; }
}

public class DatHangFormViewModel
{
    public int MADATHANG { get; set; }
    public int? MADH { get; set; }
    public int? MAKH { get; set; }
    public string? TenKhachHang { get; set; }
    public int? MADUAN { get; set; }
    public string? TenDuAn { get; set; }
    public int? MAMACBETONG { get; set; }
    public string? TenMacBeTong { get; set; }
    public float? METKHOIDATHANG { get; set; }
    public DateTime? NGAYDATHANG { get; set; }
    public int? TONGSOPHIEU { get; set; }
    public float? METKHOITICHLUY { get; set; }
    public bool HOATDONG { get; set; } = true;
    public int? MATRAM { get; set; }
    public string? TenTram { get; set; }

    public bool IsEdit => MADATHANG != 0;
}

public class DashboardViewModel
{
    public int TotalUsers { get; set; }
    public int TotalGroups { get; set; }
    public int TotalRoles { get; set; }
    public int TotalTenants { get; set; }
    public int ActiveUsers { get; set; }
    public List<AuditLogViewModel> RecentActivities { get; set; } = new();
}

public class BusinessDashboardViewModel
{
    public double TotalM3 { get; set; }
    public int TotalBatches { get; set; }
    public int TotalTickets { get; set; }
    public List<RecentBatchViewModel> RecentBatches { get; set; } = new();
    public string? StationName { get; set; }
    public DateTime SelectedDate { get; set; }
    public bool HasStation { get; set; }

    /// <summary>
    /// Station overview with operating status (shown when no specific station is selected).
    /// Mirrors the WinForms frmMain DataGridView.
    /// </summary>
    public List<StationStatusViewModel> StationStatuses { get; set; } = new();

    /// <summary>
    /// Whether to show the station overview table (admin/tenant-admin without station selected).
    /// </summary>
    public bool ShowStationOverview { get; set; }

    /// Human-readable label for the selected period, e.g. "hôm nay", "tháng này"
    public string PeriodLabel { get; set; } = "tháng này";

    /// Chart data — JSON arrays for ApexCharts (safe defaults "[]")
    public string ChartLabelsJson { get; set; } = "[]";
    public string ChartValuesJson { get; set; } = "[]";
    public string ChartTimeFilter { get; set; } = "this_month";
    public DateTime ChartFromDate { get; set; } = DateTime.Today;
    public DateTime ChartToDate { get; set; } = DateTime.Today;
}

public class RecentBatchViewModel
{
    public DateTime? Time { get; set; }
    public string? Vehicle { get; set; }
    public string? Customer { get; set; }
    public string? Grade { get; set; }
    public double M3 { get; set; }
}

/// <summary>
/// Station operating status — web equivalent of the WinForms frmMain "Trạng thái" column.
///
/// Original logic: the station software increments MC_TRAMTRON.STATUS as it operates.
/// The management app polls STATUS periodically; if the value changed since the last poll,
/// the station is considered "connected" (kết nối). If unchanged, "disconnected" (mất kết nối).
///
/// Web adaptation: since we can't maintain a persistent STATUS snapshot in a stateless web app,
/// we detect activity by checking whether the station has recent mixing records (MC_LSTRON)
/// within the current day. This is a practical equivalent — a station with today's batches
/// is actively operating.
/// </summary>
public class StationStatusViewModel
{
    public int MATRAM { get; set; }
    public string TENTRAM { get; set; } = "";
    public string? CONGSUAT { get; set; }
    public string? DIADIEM { get; set; }
    public int? SOTRAM { get; set; }

    /// <summary>
    /// Total m³ mixed today at this station.
    /// </summary>
    public double TotalM3Today { get; set; }

    /// <summary>
    /// Last customer name from today's mixing.
    /// </summary>
    public string? LastCustomer { get; set; }

    /// <summary>
    /// Last vehicle plate from today's mixing.
    /// </summary>
    public string? LastVehicle { get; set; }

    /// <summary>
    /// Last concrete grade mixed today.
    /// </summary>
    public string? LastGrade { get; set; }

    /// <summary>
    /// m³ of the last batch today.
    /// </summary>
    public double LastBatchM3 { get; set; }

    /// <summary>
    /// Whether the station is actively operating.
    /// True = STATUS value changed (original logic) / has recent activity (web logic).
    /// </summary>
    public bool IsActive { get; set; }

    /// <summary>
    /// Raw STATUS value from MC_TRAMTRON for reference.
    /// </summary>
    public int? StatusValue { get; set; }

    /// <summary>
    /// TONTAI flag — whether the station is enabled.
    /// </summary>
    public bool TONTAI { get; set; }
}

public class TramTronViewModel
{
    public int MATRAM { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập tên trạm")]
    public string TENTRAM { get; set; } = default!;

    public string? DIADIEM { get; set; }

    [MaxLength(50)]
    public string? SDT { get; set; }

    public string? CONGSUAT { get; set; }

    public int? SOTRAM { get; set; }

    public bool INPHIEUCP { get; set; }

    public bool TONTAI { get; set; } = true;

    public int MACHUTRAM { get; set; }

    public int? STATUS { get; set; }

    public DateTime? STATUS_UPDATED_AT { get; set; }

    /// <summary>
    /// Whether the station is currently connected (STATUS_UPDATED_AT within 2 minutes).
    /// </summary>
    public bool IsOperating { get; set; }
}

public class KieuDongBoViewModel
{
    public int? KIEUDONGBO { get; set; }
    public int? KIEUDONGBOMAC { get; set; }

    /// <summary>
    /// Key server — shared across all stations in the tenant.
    /// Used for authentication between server and station sync.
    /// Maps to MC_TRAMTRON.KEYSEVER (original DB column name has typo, kept for compatibility).
    /// </summary>
    public string? KEYSEVER { get; set; }
}

public class CuaVatLieuViewModel
{
    public int MACUAVL { get; set; }
    public int STTCUAVL { get; set; }
    public int MATRAM { get; set; }

    [Required(ErrorMessage = "Vui lòng chọn loại vật liệu")]
    public int? MALOAIVL { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập tên cửa")]
    public string TENCUAVL { get; set; } = default!;

    [Required(ErrorMessage = "Vui lòng nhập hệ số quy đổi")]
    public double? HESOCHUYEN { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập đơn vị tính")]
    public string? DONVITINH { get; set; }

    // Display-only
    public string? TenLoaiVL { get; set; }
}

// ── Phiếu xuất ViewModels ──

public class PhieuXuatListItemViewModel
{
    public int STTLSTRON { get; set; }
    public int? SOPHIEU { get; set; }
    public string? BIENSO { get; set; }
    public string? TENLAIXE { get; set; }
    public DateTime? NGAYTRON { get; set; }
    public DateTime? GIOBATDAU { get; set; }
    public DateTime? GIOXONG { get; set; }
    public string? TENMACBETONG { get; set; }
    public double TotalM3 { get; set; }
    public string? TENKHACHHANG { get; set; }
    public int MATRAM { get; set; }            // VIS-06: station ID for sync status lookup
    public string? TenTram { get; set; }       // VIS-06: station name, set post-query
    public bool IsStationOnline { get; set; }  // VIS-06: set post-query; drives sync badge in view
}

public class PhieuXuatIndexViewModel
{
    public string TimeFilter { get; set; } = "this_month";
    public DateTime FromDate { get; set; }
    public DateTime ToDate { get; set; }
    public string? FilterBienSo { get; set; }
    public string? FilterLaiXe { get; set; }
    public string? FilterKhachHang { get; set; }
    public List<PhieuXuatListItemViewModel> Items { get; set; } = new();
    public bool HasStation { get; set; }
    public string? StationName { get; set; }

    /// <summary>Kept for backward compat — returns FromDate.</summary>
    public DateTime SelectedDate => FromDate;
}

public class PhieuXuatDetailsViewModel
{
    // Station
    public string? TENTRAM { get; set; }

    // McLstron fields
    public int STTLSTRON { get; set; }
    public int MALSTRON { get; set; }
    public int? SOPHIEU { get; set; }
    public string? BIENSO { get; set; }
    public string? TENLAIXE { get; set; }
    public DateTime? NGAYTRON { get; set; }
    public DateTime? GIOBATDAU { get; set; }
    public DateTime? GIOXONG { get; set; }
    public string? TENMACBETONG { get; set; }
    public int? CUONGDO { get; set; }
    public int? COTLIEUMAX { get; set; }
    public string? DOSUT { get; set; }

    // McLstron extra fields
    public string? USERNAME { get; set; }

    // McLsdathang fields
    public string? TENKHACHHANG { get; set; }
    public string? TENDUAN { get; set; }
    public string? DIADIEMXD { get; set; }
    public string? TENHANGMUC { get; set; }
    public string? DIACHI { get; set; }
    public int? MADATHANG { get; set; }
    public DateTime? NGAYDATHANG { get; set; }
    public float? METKHOIDATHANG { get; set; }
    public float? METKHOITICHLUY { get; set; }
    public int? TONGSOPHIEU { get; set; }

    // Gate totals (from McLstronlscuavl) — for batch detail table columns
    public List<GateTotalViewModel> GateTotals { get; set; } = new();

    // Material totals grouped by type (XI MĂNG, CÁT, ĐÁ, NƯỚC, PHỤ GIA) — for Tổng khối lượng table
    public List<MaterialGroupViewModel> MaterialGroups { get; set; } = new();

    // Bù vật liệu (Độ ẩm, Bù sỏi, Bớt đá) per gate — only for CÁT and ĐÁ types
    public List<GateBuVatLieuViewModel> BuVatLieuList { get; set; } = new();

    // Batch details (from McLschitietmetron)
    public List<BatchDetailViewModel> Batches { get; set; } = new();

    // Design quantities per gate (SOLUONGDM from MC_LSTRONLSCUAVL), keyed by ordinal index
    public Dictionary<int, float?> GateDesignQuantities { get; set; } = new();

    // Station flag: true = show SOLUONGDM as "Cấp phối chuẩn", false = "Định mức"
    public bool InPhieuCP { get; set; }

    // Phụ gia names (from gates with COPHAIPHUGIA=true)
    public string? TenPhuGia { get; set; }
}

public class GateTotalViewModel
{
    public string TENCUAVL { get; set; } = "";
    public float? SOLUONGTHUCTE { get; set; }
}

public class MaterialGroupViewModel
{
    public string TENLOAIVL { get; set; } = ""; // CAT, DA, XIMANG, NUOC, PHUGIA
    public string DisplayName { get; set; } = ""; // XI MĂNG, CÁT, ĐÁ, NƯỚC, PHU GIA
    public List<MaterialGateViewModel> Gates { get; set; } = new();
    public string? DonViTinh { get; set; } // Kg, Lít
}

public class MaterialGateViewModel
{
    public int GateIndex { get; set; } // 1, 2, 3...
    public string TENCUAVL { get; set; } = "";
    public float? SOLUONGTHUCTE { get; set; }
}

public class GateBuVatLieuViewModel
{
    public string TENCUAVL { get; set; } = "";
    public float? DOAM { get; set; }
    public float? BUSOI { get; set; }
    public float? DOSOI { get; set; }
}

public class BatchDetailViewModel
{
    public int? SOTTMETRON { get; set; }
    public float? M3METRON { get; set; }
    // Keyed by ordinal index (position in MC_LSTRONLSCUAVL order)
    public Dictionary<int, BatchGateQuantity> GateQuantities { get; set; } = new();
}

public class BatchGateQuantity
{
    public float? SOLUONG { get; set; }
    public float? SOLUONGT { get; set; }
    public float? SOLUONGCP { get; set; }
}

// ── Thống kê sản lượng ──

public class ThongKeIndexViewModel
{
    public string TimeFilter { get; set; } = "this_month";
    public DateTime FromDate { get; set; }
    public DateTime ToDate { get; set; }
    public string? FilterKhachHang { get; set; }
    public string? FilterBienSo { get; set; }
    public string? FilterMacBeTong { get; set; }
    public string? FilterDuAn { get; set; }
    public string? FilterHangMuc { get; set; }

    // View mode: "chi_tiet" or "tong_hop"
    public string ViewMode { get; set; } = "chi_tiet";
    public bool GroupKH { get; set; } = true;
    public bool GroupXe { get; set; } = true;
    public bool GroupMac { get; set; } = true;
    public bool GroupHM { get; set; } = true;

    // Per-batch rows (each batch = 1 row, as per legacy code)
    public List<ThongKeRowViewModel> Rows { get; set; } = new();

    // Gate columns: ordered gate names from MC_CUAVL
    public List<string> GateColumns { get; set; } = new();

    // Footer totals
    public double TotalM3 { get; set; }
    public double TotalKg { get; set; }
    public Dictionary<string, ThongKeGateQuantity> GateTotals { get; set; } = new();

    // Material summary (Thống kê tổng) grouped by LOAIVL type
    public List<ThongKeMaterialSummary> MaterialSummary { get; set; } = new();

    // Dropdown options
    public List<string> KhachHangOptions { get; set; } = new();
    public List<string> DuAnOptions { get; set; } = new();
    public List<string> MacBeTongOptions { get; set; } = new();
    public List<string> XeOptions { get; set; } = new();
    public List<string> HangMucOptions { get; set; } = new();

    public bool HasStation { get; set; }
    public string? StationName { get; set; }

    // ── UX-04 chart (Plan 03-03) ──
    /// <summary>JSON array of X-axis labels (station name for all-station mode, "dd/MM" for daily, "Tuần W" for weekly).</summary>
    public string ChartLabelsJson { get; set; } = "[]";
    /// <summary>JSON array of Y-axis m³ totals (double).</summary>
    public string ChartValuesJson { get; set; } = "[]";
    /// <summary>Echo of the effective time filter key (today|yesterday|this_week|last_week|this_month|last_month|custom). Default: this_month.</summary>
    public string ChartTimeFilter { get; set; } = "this_month";
    /// <summary>True when chart groups by station (one bar per station); false when grouping by date/week for a single station.</summary>
    public bool ChartIsAllStation { get; set; }
}

public class ThongKeRowViewModel
{
    public int STTLSTRON { get; set; }
    public int? SOPHIEU { get; set; }
    public DateTime? NGAYTRON { get; set; }
    public DateTime? GIOBATDAU { get; set; }
    public DateTime? GIOXONG { get; set; }
    public string? TENKHACHHANG { get; set; }
    public string? TENDUAN { get; set; }
    public string? TENHANGMUC { get; set; }
    public string? DIADIEMXD { get; set; }
    public string? BIENSO { get; set; }
    public string? TENMACBETONG { get; set; }
    public double M3METRON { get; set; } // per-batch m³
    public string? TenPhuGia { get; set; }
    public Dictionary<string, ThongKeGateQuantity> GateQuantities { get; set; } = new();
}

public class ThongKeGateQuantity
{
    public float SOLUONG { get; set; }
    public float SOLUONGT { get; set; }
}

public class ThongKeMaterialSummary
{
    public string DisplayName { get; set; } = ""; // CÁT, ĐÁ, XI MĂNG, NƯỚC, PHU GIA
    public List<float> GateValues { get; set; } = new(); // per-gate totals
    public string DonViTinh { get; set; } = "Kg";
}
