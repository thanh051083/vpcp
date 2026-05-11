namespace VPCP.Core.Constants;

/// <summary>
/// System-defined permission codes. Pattern: Module.Action
/// 
/// SYSTEM permissions: only for SuperAdmin. Never granted to tenants.
/// TENANT permissions: SuperAdmin assigns a subset to each tenant.
///   TenantAdmin has full tenant permissions (from the tenant's pool).
///   Tenant custom roles pick from the tenant's pool.
/// </summary>
public static class PermissionCodes
{
    // ── SYSTEM-ONLY permissions (SuperAdmin) ──

    // Tenant management
    public const string TenantsView = "Tenants.View";
    public const string TenantsCreate = "Tenants.Create";
    public const string TenantsEdit = "Tenants.Edit";
    public const string TenantsDelete = "Tenants.Delete";
    public const string TenantsPermissions = "Tenants.Permissions"; // Configure tenant permissions

    // Settings
    public const string SettingsView = "Settings.View";
    public const string SettingsEdit = "Settings.Edit";

    // Audit (system-wide)
    public const string AuditView = "Audit.View";

    // Error logs (system-wide)
    public const string ErrorLogsView = "ErrorLogs.View";

    // Menu administration (Phase 7)
    public const string MenuAdminView = "MenuAdmin.View";
    // Menu administration edit — POST actions SaveConfig + ResetConfig (Phase 8)
    public const string MenuAdminEdit = "MenuAdmin.Edit";

    // ── TENANT permissions (assignable to tenants) ──

    // Dashboard
    public const string DashboardView = "Dashboard.View";

    // User management
    public const string UsersView = "Users.View";
    public const string UsersCreate = "Users.Create";
    public const string UsersEdit = "Users.Edit";
    public const string UsersDelete = "Users.Delete";
    public const string UsersResetPassword = "Users.ResetPassword";

    // Group management
    public const string GroupsView = "Groups.View";
    public const string GroupsCreate = "Groups.Create";
    public const string GroupsEdit = "Groups.Edit";
    public const string GroupsDelete = "Groups.Delete";

    // Role management (within tenant)
    public const string RolesView = "Roles.View";
    public const string RolesCreate = "Roles.Create";
    public const string RolesEdit = "Roles.Edit";
    public const string RolesDelete = "Roles.Delete";

    // Permission assignment (within tenant)
    public const string PermissionsView = "Permissions.View";
    public const string PermissionsAssign = "Permissions.Assign";

    // ── BUSINESS permissions (M002) ──

    // Danh mục (master data)
    public const string DanhMucView = "DanhMuc.View";
    public const string DanhMucCreate = "DanhMuc.Create";
    public const string DanhMucEdit = "DanhMuc.Edit";
    public const string DanhMucDelete = "DanhMuc.Delete";

    // Máy bê tông
    public const string MacBeTongView = "MacBeTong.View";
    public const string MacBeTongCreate = "MacBeTong.Create";
    public const string MacBeTongEdit = "MacBeTong.Edit";
    public const string MacBeTongDelete = "MacBeTong.Delete";

    // Đặt hàng
    public const string DatHangView = "DatHang.View";
    public const string DatHangCreate = "DatHang.Create";
    public const string DatHangEdit = "DatHang.Edit";
    public const string DatHangDelete = "DatHang.Delete";

    // Phiếu xuất
    public const string PhieuXuatView = "PhieuXuat.View";

    // Thống kê sản lượng
    public const string ThongKeView = "ThongKe.View";

    // Dashboard nghiệp vụ
    public const string DashboardBusinessView = "DashboardBusiness.View";

    // Cài đặt (trạm trộn, cấu hình)
    public const string CaiDatView = "CaiDat.View";
    public const string CaiDatCreate = "CaiDat.Create";
    public const string CaiDatEdit = "CaiDat.Edit";
    public const string CaiDatDelete = "CaiDat.Delete";

    // Template management (Phase 6)
    public const string TemplatesView      = "Templates.View";
    public const string TemplatesUpload    = "Templates.Upload";
    public const string TemplatesDelete    = "Templates.Delete";
    public const string TemplatesConfigure = "Templates.Configure";

    /// <summary>
    /// System-only permission codes. Never assignable to tenants.
    /// </summary>
    public static readonly string[] SystemOnly = new[]
    {
        TenantsView, TenantsCreate, TenantsEdit, TenantsDelete, TenantsPermissions,
        SettingsView, SettingsEdit,
        AuditView,
        ErrorLogsView,
        MenuAdminView,
        MenuAdminEdit    // Phase 8: save + reset config actions
    };

    /// <summary>
    /// Tenant-level permission codes. Can be assigned to tenants by SuperAdmin.
    /// </summary>
    public static readonly string[] TenantAssignable = new[]
    {
        DashboardView,
        UsersView, UsersCreate, UsersEdit, UsersDelete, UsersResetPassword,
        GroupsView, GroupsCreate, GroupsEdit, GroupsDelete,
        RolesView, RolesCreate, RolesEdit, RolesDelete,
        PermissionsView, PermissionsAssign,
        DanhMucView, DanhMucCreate, DanhMucEdit, DanhMucDelete,
        MacBeTongView, MacBeTongCreate, MacBeTongEdit, MacBeTongDelete,
        DatHangView, DatHangCreate, DatHangEdit, DatHangDelete,
        PhieuXuatView,
        ThongKeView,
        DashboardBusinessView,
        CaiDatView, CaiDatCreate, CaiDatEdit, CaiDatDelete,
        TemplatesView, TemplatesUpload, TemplatesDelete, TemplatesConfigure
    };
}
