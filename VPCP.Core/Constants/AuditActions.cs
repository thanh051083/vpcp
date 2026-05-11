namespace VPCP.Core.Constants;

/// <summary>
/// Standardized audit action codes used throughout the system.
/// These are the values stored in AuditLog.Action.
/// </summary>
public static class AuditActions
{
    // Authentication
    public const string Login = "Đăng nhập";
    public const string Logout = "Đăng xuất";
    public const string LoginFailed = "Đăng nhập thất bại";
    public const string AccountLockedOut = "Tài khoản bị khóa";

    // User management
    public const string CreateUser = "Tạo người dùng";
    public const string UpdateUser = "Cập nhật người dùng";
    public const string DeactivateUser = "Vô hiệu người dùng";
    public const string ResetPassword = "Đặt lại mật khẩu";

    // Profile
    public const string UpdateProfile = "Cập nhật hồ sơ";
    public const string ChangePassword = "Đổi mật khẩu";
    public const string ChangeLanguage = "Thay đổi ngôn ngữ";

    // Tenant management
    public const string CreateTenant = "Tạo khách hàng";
    public const string UpdateTenant = "Cập nhật khách hàng";
    public const string DeleteTenant = "Xóa khách hàng";

    // Group management
    public const string CreateGroup = "Tạo nhóm";
    public const string UpdateGroup = "Cập nhật nhóm";
    public const string DeleteGroup = "Xóa nhóm";

    // Role management
    public const string CreateRole = "Tạo vai trò";
    public const string UpdateRole = "Cập nhật vai trò";
    public const string DeleteRole = "Xóa vai trò";

    // Settings
    public const string UpdateSettings = "Cập nhật thiết lập";
    public const string TestSmtp = "Kiểm tra SMTP";

    // System
    public const string CleanupAuditLogs = "Dọn nhật ký cũ";

    // Danh mục — Khách hàng (DM = danh mục, distinguish from Tenant "khách hàng")
    public const string CreateKhachHang = "Tạo khách hàng (DM)";
    public const string UpdateKhachHang = "Cập nhật khách hàng (DM)";
    public const string DeleteKhachHang = "Xóa khách hàng (DM)";

    // Danh mục — Dự án
    public const string CreateDuan = "Tạo dự án";
    public const string UpdateDuan = "Cập nhật dự án";
    public const string DeleteDuan = "Xóa dự án";

    // Danh mục — Xe
    public const string CreateXe = "Tạo xe";
    public const string UpdateXe = "Cập nhật xe";
    public const string DeleteXe = "Xóa xe";

    // Danh mục — Phụ gia
    public const string CreatePhuGia = "Tạo phụ gia";
    public const string UpdatePhuGia = "Cập nhật phụ gia";
    public const string DeletePhuGia = "Xóa phụ gia";

    // Danh mục — Mác bê tông
    public const string CreateMacBeTong = "Tạo cấp phối";
    public const string UpdateMacBeTong = "Cập nhật cấp phối";
    public const string DeleteMacBeTong = "Xóa cấp phối";

    // Đặt hàng
    public const string CreateDatHang = "Tạo đặt hàng";
    public const string UpdateDatHang = "Cập nhật đặt hàng";
    public const string DeleteDatHang = "Xóa đặt hàng";

    // Trạm trộn
    public const string CreateTramTron = "Tạo trạm trộn";
    public const string UpdateTramTron = "Cập nhật trạm trộn";
    public const string DeleteTramTron = "Xóa trạm trộn";

    // Cửa vật liệu
    public const string CreateCuaVatLieu = "Tạo cửa vật liệu";
    public const string UpdateCuaVatLieu = "Cập nhật cửa vật liệu";
    public const string DeleteCuaVatLieu = "Xóa cửa vật liệu";
    public const string InitCuaVatLieu = "Khởi tạo cửa vật liệu";

    // Template management (Phase 6) — D-17: audit actions stay Vietnamese (I18N-03)
    public const string TemplateUpload    = "Tải lên template";
    public const string TemplateDelete    = "Xóa template";
    public const string TemplateButtonMap = "Cấu hình nút xuất template";
    public const string TemplateExport    = "Xuất phiếu từ template";

    // Menu configuration (Phase 8)
    public const string MenuConfigSave  = "Lưu cấu hình menu";
    public const string MenuConfigReset = "Reset cấu hình menu";
    public const string MenuGroupCreate = "Tạo nhóm menu";
    public const string MenuItemDelete  = "Xóa mục menu";

    /// <summary>
    /// All actions for dropdown filter in Audit view.
    /// </summary>
    public static readonly string[] All = new[]
    {
        Login, Logout, LoginFailed, AccountLockedOut,
        CreateUser, UpdateUser, DeactivateUser, ResetPassword,
        UpdateProfile, ChangePassword, ChangeLanguage,
        CreateTenant, UpdateTenant, DeleteTenant,
        CreateGroup, UpdateGroup, DeleteGroup,
        CreateRole, UpdateRole, DeleteRole,
        UpdateSettings, TestSmtp, CleanupAuditLogs,
        CreateKhachHang, UpdateKhachHang, DeleteKhachHang,
        CreateDuan, UpdateDuan, DeleteDuan,
        CreateXe, UpdateXe, DeleteXe,
        CreatePhuGia, UpdatePhuGia, DeletePhuGia,
        CreateMacBeTong, UpdateMacBeTong, DeleteMacBeTong,
        CreateDatHang, UpdateDatHang, DeleteDatHang,
        CreateTramTron, UpdateTramTron, DeleteTramTron,
        CreateCuaVatLieu, UpdateCuaVatLieu, DeleteCuaVatLieu, InitCuaVatLieu,
        TemplateUpload, TemplateDelete, TemplateButtonMap, TemplateExport,
        MenuConfigSave, MenuConfigReset, MenuGroupCreate, MenuItemDelete
    };
}
