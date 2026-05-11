using System.ComponentModel.DataAnnotations;
using VPCP.Web.Models;
using FluentAssertions;

namespace VPCP.Tests.Unit;

/// <summary>
/// Extended ViewModel validation tests — covers DataAnnotation rules
/// for all form ViewModels (Required, MaxLength, EmailAddress, etc.)
/// These catch missing validation attributes that would let bad data through.
/// </summary>
public class ViewModelValidationExtendedTests
{
    private static List<ValidationResult> Validate(object model)
    {
        var results = new List<ValidationResult>();
        var ctx = new ValidationContext(model);
        Validator.TryValidateObject(model, ctx, results, validateAllProperties: true);
        return results;
    }

    // ── TramTronViewModel ──

    [Fact]
    public void TramTron_RequiresTenTram()
    {
        var model = new TramTronViewModel { TENTRAM = null! };
        Validate(model).Should().Contain(r => r.MemberNames.Contains("TENTRAM"));
    }

    [Fact]
    public void TramTron_EmptyName_Fails()
    {
        var model = new TramTronViewModel { TENTRAM = "" };
        Validate(model).Should().Contain(r => r.MemberNames.Contains("TENTRAM"));
    }

    [Fact]
    public void TramTron_ValidName_Passes()
    {
        var model = new TramTronViewModel { TENTRAM = "Trạm Trộn 1" };
        var results = Validate(model);
        results.Should().NotContain(r => r.MemberNames.Contains("TENTRAM"));
    }

    [Fact]
    public void TramTron_SDT_MaxLength50()
    {
        var model = new TramTronViewModel
        {
            TENTRAM = "Test",
            SDT = new string('0', 51) // exceeds 50
        };
        Validate(model).Should().Contain(r => r.MemberNames.Contains("SDT"));
    }

    // ── KhachHangViewModel ──

    [Fact]
    public void KhachHang_RequiresTenKhachHang()
    {
        var model = new KhachHangViewModel { TENKHACHHANG = null! };
        Validate(model).Should().Contain(r => r.MemberNames.Contains("TENKHACHHANG"));
    }

    [Fact]
    public void KhachHang_ValidName_Passes()
    {
        var model = new KhachHangViewModel { TENKHACHHANG = "Công ty ABC" };
        Validate(model).Should().NotContain(r => r.MemberNames.Contains("TENKHACHHANG"));
    }

    // ── DuAnViewModel ──

    [Fact]
    public void DuAn_RequiresTenDuAn()
    {
        var model = new DuAnViewModel { TENDUAN = null! };
        Validate(model).Should().Contain(r => r.MemberNames.Contains("TENDUAN"));
    }

    // ── XeViewModel ──

    [Fact]
    public void Xe_RequiresBienSo()
    {
        var model = new XeViewModel { BIENSO = null! };
        Validate(model).Should().Contain(r => r.MemberNames.Contains("BIENSO"));
    }

    [Fact]
    public void Xe_EmptyBienSo_Fails()
    {
        var model = new XeViewModel { BIENSO = "" };
        Validate(model).Should().Contain(r => r.MemberNames.Contains("BIENSO"));
    }

    // ── PhuGiaViewModel ──

    [Fact]
    public void PhuGia_RequiresTenPG()
    {
        var model = new PhuGiaViewModel { TENPG = null! };
        Validate(model).Should().Contain(r => r.MemberNames.Contains("TENPG"));
    }

    // ── CuaVatLieuViewModel ──

    [Fact]
    public void CuaVatLieu_RequiresAll()
    {
        var model = new CuaVatLieuViewModel
        {
            TENCUAVL = null!,
            MALOAIVL = null,
            HESOCHUYEN = null,
            DONVITINH = null
        };
        var results = Validate(model);
        results.Should().Contain(r => r.MemberNames.Contains("TENCUAVL"));
        results.Should().Contain(r => r.MemberNames.Contains("MALOAIVL"));
        results.Should().Contain(r => r.MemberNames.Contains("HESOCHUYEN"));
        results.Should().Contain(r => r.MemberNames.Contains("DONVITINH"));
    }

    [Fact]
    public void CuaVatLieu_Valid_Passes()
    {
        var model = new CuaVatLieuViewModel
        {
            TENCUAVL = "Cửa xi măng",
            MALOAIVL = 5,
            HESOCHUYEN = 1.0,
            DONVITINH = "kg"
        };
        var results = Validate(model);
        results.Should().NotContain(r => r.MemberNames.Contains("TENCUAVL"));
        results.Should().NotContain(r => r.MemberNames.Contains("MALOAIVL"));
    }

    // ── MacBeTongFormViewModel ──

    [Fact]
    public void MacBeTong_RequiresFields()
    {
        var model = new MacBeTongFormViewModel
        {
            TENMACBETONG = null!,
            CUONGDO = null,
            COTLIEUMAX = null,
            DOSUT = null,
            DONGIA = null
        };
        var results = Validate(model);
        results.Should().Contain(r => r.MemberNames.Contains("TENMACBETONG"));
        results.Should().Contain(r => r.MemberNames.Contains("CUONGDO"));
        results.Should().Contain(r => r.MemberNames.Contains("COTLIEUMAX"));
        results.Should().Contain(r => r.MemberNames.Contains("DOSUT"));
        results.Should().Contain(r => r.MemberNames.Contains("DONGIA"));
    }

    [Fact]
    public void MacBeTong_IsEdit_BasedOnId()
    {
        var newModel = new MacBeTongFormViewModel { MAMACBETONG = 0 };
        newModel.IsEdit.Should().BeFalse();

        var editModel = new MacBeTongFormViewModel { MAMACBETONG = 42 };
        editModel.IsEdit.Should().BeTrue();
    }

    // ── LoginViewModel ──

    [Fact]
    public void Login_RequiresEmailAndPassword()
    {
        var model = new LoginViewModel { Email = null!, Password = null! };
        var results = Validate(model);
        results.Should().Contain(r => r.MemberNames.Contains("Email"));
        results.Should().Contain(r => r.MemberNames.Contains("Password"));
    }

    [Fact]
    public void Login_InvalidEmail_Fails()
    {
        var model = new LoginViewModel { Email = "not-an-email", Password = "test" };
        Validate(model).Should().Contain(r => r.MemberNames.Contains("Email"));
    }

    // ── ChangePasswordViewModel ──

    [Fact]
    public void ChangePassword_RequiresAllFields()
    {
        var model = new ChangePasswordViewModel
        {
            CurrentPassword = null!,
            NewPassword = null!,
            ConfirmPassword = null!
        };
        var results = Validate(model);
        results.Should().Contain(r => r.MemberNames.Contains("CurrentPassword"));
        results.Should().Contain(r => r.MemberNames.Contains("NewPassword"));
        results.Should().Contain(r => r.MemberNames.Contains("ConfirmPassword"));
    }

    [Fact]
    public void ChangePassword_MinLength8()
    {
        var model = new ChangePasswordViewModel
        {
            CurrentPassword = "old",
            NewPassword = "short",   // < 8
            ConfirmPassword = "short"
        };
        Validate(model).Should().Contain(r => r.MemberNames.Contains("NewPassword"));
    }

    [Fact]
    public void ChangePassword_MismatchConfirm_Fails()
    {
        var model = new ChangePasswordViewModel
        {
            CurrentPassword = "old",
            NewPassword = "newpassword123",
            ConfirmPassword = "differentpassword"
        };
        Validate(model).Should().Contain(r => r.MemberNames.Contains("ConfirmPassword"));
    }

    // ── TenantViewModel ──

    [Fact]
    public void Tenant_RequiresNameAndCode()
    {
        var model = new TenantViewModel { Name = null!, Code = null! };
        var results = Validate(model);
        results.Should().Contain(r => r.MemberNames.Contains("Name"));
        results.Should().Contain(r => r.MemberNames.Contains("Code"));
    }

    [Fact]
    public void Tenant_CodeMustBeUppercaseAlphanumeric()
    {
        var model = new TenantViewModel { Name = "Test", Code = "lower-case" };
        Validate(model).Should().Contain(r => r.MemberNames.Contains("Code"));

        model.Code = "VALID_CODE_123";
        Validate(model).Should().NotContain(r => r.MemberNames.Contains("Code"));
    }

    // ── UserViewModel ──

    [Fact]
    public void User_RequiresFullNameAndEmail()
    {
        var model = new UserViewModel { FullName = null!, Email = null! };
        var results = Validate(model);
        results.Should().Contain(r => r.MemberNames.Contains("FullName"));
        results.Should().Contain(r => r.MemberNames.Contains("Email"));
    }

    [Fact]
    public void User_InvalidEmail_Fails()
    {
        var model = new UserViewModel { FullName = "Test", Email = "bad-email" };
        Validate(model).Should().Contain(r => r.MemberNames.Contains("Email"));
    }

    [Fact]
    public void User_PasswordMinLength8()
    {
        var model = new UserViewModel
        {
            FullName = "Test",
            Email = "test@test.com",
            Password = "short",
            ConfirmPassword = "short"
        };
        Validate(model).Should().Contain(r => r.MemberNames.Contains("Password"));
    }

    [Fact]
    public void User_PasswordConfirmMismatch_Fails()
    {
        var model = new UserViewModel
        {
            FullName = "Test",
            Email = "test@test.com",
            Password = "longpassword1",
            ConfirmPassword = "longpassword2"
        };
        Validate(model).Should().Contain(r => r.MemberNames.Contains("ConfirmPassword"));
    }

    // ── RoleViewModel ──

    [Fact]
    public void Role_RequiresName()
    {
        var model = new RoleViewModel { Name = null! };
        Validate(model).Should().Contain(r => r.MemberNames.Contains("Name"));
    }

    // ── GroupViewModel ──

    [Fact]
    public void Group_RequiresName()
    {
        var model = new GroupViewModel { Name = null! };
        Validate(model).Should().Contain(r => r.MemberNames.Contains("Name"));
    }

    // ── PhieuXuatIndexViewModel ──

    [Fact]
    public void PhieuXuatIndex_SelectedDate_IsFromDate()
    {
        var model = new PhieuXuatIndexViewModel
        {
            FromDate = new DateTime(2025, 3, 15),
            ToDate = new DateTime(2025, 3, 20)
        };
        model.SelectedDate.Should().Be(new DateTime(2025, 3, 15));
    }

    // ── ErrorViewModel ──

    [Fact]
    public void ErrorViewModel_ShowRequestId_WhenSet()
    {
        var model = new ErrorViewModel { RequestId = "abc-123" };
        model.ShowRequestId.Should().BeTrue();

        model.RequestId = null;
        model.ShowRequestId.Should().BeFalse();

        model.RequestId = "";
        model.ShowRequestId.Should().BeFalse();
    }

    [Fact]
    public void ErrorViewModel_DefaultValues()
    {
        var model = new ErrorViewModel();
        model.Title.Should().NotBeNullOrEmpty();
        model.Description.Should().NotBeNullOrEmpty();
        model.Icon.Should().NotBeNullOrEmpty();
        model.Category.Should().Be("unknown");
        model.Suggestions.Should().NotBeNull();
    }
}
