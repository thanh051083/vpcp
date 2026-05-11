using VPCP.Core.Constants;
using FluentAssertions;

namespace VPCP.Tests.Unit;

public class ConstantsTests
{
    [Fact]
    public void PermissionCodes_Follow_Module_Action_Pattern()
    {
        var allCodes = typeof(PermissionCodes)
            .GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
            .Where(f => f.FieldType == typeof(string))
            .Select(f => (string)f.GetValue(null)!)
            .ToList();

        allCodes.Should().NotBeEmpty();
        allCodes.Should().OnlyContain(c => c.Contains('.'),
            "all permission codes should follow Module.Action pattern");
    }

    [Fact]
    public void PermissionCodes_Are_Unique()
    {
        var allCodes = typeof(PermissionCodes)
            .GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
            .Where(f => f.FieldType == typeof(string))
            .Select(f => (string)f.GetValue(null)!)
            .ToList();

        allCodes.Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void PermissionCodes_Has_CRUD_For_Users()
    {
        PermissionCodes.UsersView.Should().Be("Users.View");
        PermissionCodes.UsersCreate.Should().Be("Users.Create");
        PermissionCodes.UsersEdit.Should().Be("Users.Edit");
        PermissionCodes.UsersDelete.Should().Be("Users.Delete");
    }

    [Fact]
    public void PermissionCodes_SystemOnly_And_TenantAssignable_Are_Disjoint()
    {
        var overlap = PermissionCodes.SystemOnly.Intersect(PermissionCodes.TenantAssignable);
        overlap.Should().BeEmpty("system-only and tenant permissions must not overlap");
    }

    [Fact]
    public void PermissionCodes_SystemOnly_Contains_Tenants_Settings_Audit()
    {
        PermissionCodes.SystemOnly.Should().Contain(PermissionCodes.TenantsView);
        PermissionCodes.SystemOnly.Should().Contain(PermissionCodes.SettingsEdit);
        PermissionCodes.SystemOnly.Should().Contain(PermissionCodes.AuditView);
    }

    [Fact]
    public void PermissionCodes_TenantAssignable_Contains_Users_Groups_Roles()
    {
        PermissionCodes.TenantAssignable.Should().Contain(PermissionCodes.UsersView);
        PermissionCodes.TenantAssignable.Should().Contain(PermissionCodes.GroupsView);
        PermissionCodes.TenantAssignable.Should().Contain(PermissionCodes.RolesView);
    }

    [Fact]
    public void PermissionCodes_Has_CRUD_For_DanhMuc()
    {
        PermissionCodes.DanhMucView.Should().Be("DanhMuc.View");
        PermissionCodes.DanhMucCreate.Should().Be("DanhMuc.Create");
        PermissionCodes.DanhMucEdit.Should().Be("DanhMuc.Edit");
        PermissionCodes.DanhMucDelete.Should().Be("DanhMuc.Delete");
    }

    [Fact]
    public void PermissionCodes_Has_CRUD_For_MacBeTong()
    {
        PermissionCodes.MacBeTongView.Should().Be("MacBeTong.View");
        PermissionCodes.MacBeTongCreate.Should().Be("MacBeTong.Create");
        PermissionCodes.MacBeTongEdit.Should().Be("MacBeTong.Edit");
        PermissionCodes.MacBeTongDelete.Should().Be("MacBeTong.Delete");
    }

    [Fact]
    public void PermissionCodes_Has_CRUD_For_DatHang()
    {
        PermissionCodes.DatHangView.Should().Be("DatHang.View");
        PermissionCodes.DatHangCreate.Should().Be("DatHang.Create");
        PermissionCodes.DatHangEdit.Should().Be("DatHang.Edit");
        PermissionCodes.DatHangDelete.Should().Be("DatHang.Delete");
    }

    [Fact]
    public void PermissionCodes_Has_DashboardBusiness_View()
    {
        PermissionCodes.DashboardBusinessView.Should().Be("DashboardBusiness.View");
    }

    [Fact]
    public void PermissionCodes_TenantAssignable_Contains_Business_Permissions()
    {
        var businessCodes = new[]
        {
            PermissionCodes.DanhMucView, PermissionCodes.DanhMucCreate,
            PermissionCodes.DanhMucEdit, PermissionCodes.DanhMucDelete,
            PermissionCodes.MacBeTongView, PermissionCodes.MacBeTongCreate,
            PermissionCodes.MacBeTongEdit, PermissionCodes.MacBeTongDelete,
            PermissionCodes.DatHangView, PermissionCodes.DatHangCreate,
            PermissionCodes.DatHangEdit, PermissionCodes.DatHangDelete,
            PermissionCodes.DashboardBusinessView
        };

        foreach (var code in businessCodes)
        {
            PermissionCodes.TenantAssignable.Should().Contain(code,
                $"'{code}' should be in TenantAssignable");
        }
    }

    [Fact]
    public void AuditActions_Has_DanhMuc_Actions()
    {
        AuditActions.CreateKhachHang.Should().Be("Tạo khách hàng (DM)");
        AuditActions.UpdateKhachHang.Should().Be("Cập nhật khách hàng (DM)");
        AuditActions.DeleteKhachHang.Should().Be("Xóa khách hàng (DM)");
        AuditActions.CreateDuan.Should().Be("Tạo dự án");
        AuditActions.UpdateDuan.Should().Be("Cập nhật dự án");
        AuditActions.DeleteDuan.Should().Be("Xóa dự án");
        AuditActions.CreateXe.Should().Be("Tạo xe");
        AuditActions.UpdateXe.Should().Be("Cập nhật xe");
        AuditActions.DeleteXe.Should().Be("Xóa xe");
        AuditActions.CreatePhuGia.Should().Be("Tạo phụ gia");
        AuditActions.UpdatePhuGia.Should().Be("Cập nhật phụ gia");
        AuditActions.DeletePhuGia.Should().Be("Xóa phụ gia");
    }

    [Fact]
    public void AuditActions_All_Contains_DanhMuc_Actions()
    {
        AuditActions.All.Should().Contain(AuditActions.CreateKhachHang);
        AuditActions.All.Should().Contain(AuditActions.CreateDuan);
        AuditActions.All.Should().Contain(AuditActions.CreateXe);
        AuditActions.All.Should().Contain(AuditActions.CreatePhuGia);
    }

    [Fact]
    public void AuditActions_Has_MacBeTong_Actions()
    {
        AuditActions.CreateMacBeTong.Should().Be("Tạo cấp phối");
        AuditActions.UpdateMacBeTong.Should().Be("Cập nhật cấp phối");
        AuditActions.DeleteMacBeTong.Should().Be("Xóa cấp phối");
    }

    [Fact]
    public void AuditActions_All_Contains_MacBeTong_Actions()
    {
        AuditActions.All.Should().Contain(AuditActions.CreateMacBeTong);
        AuditActions.All.Should().Contain(AuditActions.UpdateMacBeTong);
        AuditActions.All.Should().Contain(AuditActions.DeleteMacBeTong);
    }

    [Fact]
    public void AuditActions_Has_CRUD_For_DatHang()
    {
        AuditActions.CreateDatHang.Should().Be("Tạo đặt hàng");
        AuditActions.UpdateDatHang.Should().Be("Cập nhật đặt hàng");
        AuditActions.DeleteDatHang.Should().Be("Xóa đặt hàng");

        AuditActions.All.Should().Contain(AuditActions.CreateDatHang);
        AuditActions.All.Should().Contain(AuditActions.UpdateDatHang);
        AuditActions.All.Should().Contain(AuditActions.DeleteDatHang);
    }

    [Fact]
    public void SystemRoles_Has_SuperAdmin_And_TenantAdmin()
    {
        SystemRoles.SuperAdmin.Should().Be("SuperAdmin");
        SystemRoles.TenantAdmin.Should().Be("TenantAdmin");

        var allFields = typeof(SystemRoles)
            .GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
            .Where(f => f.FieldType == typeof(string))
            .Select(f => (string)f.GetValue(null)!)
            .ToList();
        allFields.Should().HaveCount(2);
    }

    [Fact]
    public void AuditActions_AllArray_ContainsTemplateActions()
    {
        AuditActions.All.Should().Contain(AuditActions.TemplateUpload);
        AuditActions.All.Should().Contain(AuditActions.TemplateDelete);
        AuditActions.All.Should().Contain(AuditActions.TemplateButtonMap);
        AuditActions.All.Should().Contain(AuditActions.TemplateExport);
    }

    [Fact]
    public void AuditActions_TemplateConstants_AreVietnamese()
    {
        AuditActions.TemplateUpload.Should().Be("Tải lên template");
        AuditActions.TemplateDelete.Should().Be("Xóa template");
        AuditActions.TemplateButtonMap.Should().Be("Cấu hình nút xuất template");
        AuditActions.TemplateExport.Should().Be("Xuất phiếu từ template");
    }
}
