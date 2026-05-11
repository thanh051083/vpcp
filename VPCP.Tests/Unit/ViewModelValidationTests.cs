using System.ComponentModel.DataAnnotations;
using VPCP.Web.Models;
using FluentAssertions;

namespace VPCP.Tests.Unit;

public class ViewModelValidationTests
{
    private static List<ValidationResult> Validate(object model)
    {
        var results = new List<ValidationResult>();
        var ctx = new ValidationContext(model);
        Validator.TryValidateObject(model, ctx, results, true);
        return results;
    }

    [Fact]
    public void LoginViewModel_Requires_Email_And_Password()
    {
        var model = new LoginViewModel();
        var results = Validate(model);

        results.Should().Contain(r => r.MemberNames.Contains("Email"));
        results.Should().Contain(r => r.MemberNames.Contains("Password"));
    }

    [Fact]
    public void LoginViewModel_Rejects_Invalid_Email()
    {
        var model = new LoginViewModel { Email = "not-an-email", Password = "pass" };
        var results = Validate(model);

        results.Should().Contain(r => r.MemberNames.Contains("Email"));
    }

    [Fact]
    public void LoginViewModel_Valid()
    {
        var model = new LoginViewModel { Email = "test@test.com", Password = "pass" };
        var results = Validate(model);

        results.Should().BeEmpty();
    }

    [Fact]
    public void UserViewModel_Requires_FullName_And_Email()
    {
        var model = new UserViewModel();
        var results = Validate(model);

        results.Should().Contain(r => r.MemberNames.Contains("FullName"));
        results.Should().Contain(r => r.MemberNames.Contains("Email"));
    }

    [Fact]
    public void TenantViewModel_Code_Must_Be_Uppercase_Alphanumeric()
    {
        var model = new TenantViewModel
        {
            Name = "Test",
            Code = "lower-case!",
        };
        var results = Validate(model);

        results.Should().Contain(r => r.MemberNames.Contains("Code"));
    }

    [Fact]
    public void TenantViewModel_Valid_Code()
    {
        var model = new TenantViewModel { Name = "Test", Code = "ABC_123" };
        var results = Validate(model);

        results.Should().NotContain(r => r.MemberNames.Contains("Code"));
    }

    [Fact]
    public void ChangePasswordViewModel_Passwords_Must_Match()
    {
        var model = new ChangePasswordViewModel
        {
            CurrentPassword = "old",
            NewPassword = "NewPass123!",
            ConfirmPassword = "Different!"
        };
        var results = Validate(model);

        results.Should().Contain(r => r.MemberNames.Contains("ConfirmPassword"));
    }

    [Fact]
    public void ChangePasswordViewModel_Valid()
    {
        var model = new ChangePasswordViewModel
        {
            CurrentPassword = "old",
            NewPassword = "NewPass123!",
            ConfirmPassword = "NewPass123!"
        };
        var results = Validate(model);

        results.Should().BeEmpty();
    }

    [Fact]
    public void RoleViewModel_Requires_Name()
    {
        var model = new RoleViewModel();
        var results = Validate(model);

        results.Should().Contain(r => r.MemberNames.Contains("Name"));
    }

    [Fact]
    public void GroupViewModel_Requires_Name()
    {
        var model = new GroupViewModel();
        var results = Validate(model);

        results.Should().Contain(r => r.MemberNames.Contains("Name"));
    }

    [Fact]
    public void KhachHangViewModel_Requires_TENKHACHHANG()
    {
        var model = new KhachHangViewModel();
        var results = Validate(model);

        results.Should().Contain(r => r.MemberNames.Contains("TENKHACHHANG"));
    }

    [Fact]
    public void KhachHangViewModel_Valid()
    {
        var model = new KhachHangViewModel { TENKHACHHANG = "Công ty ABC" };
        var results = Validate(model);

        results.Should().BeEmpty();
    }

    // ── DuAnViewModel ──

    [Fact]
    public void DuAnViewModel_Requires_TENDUAN()
    {
        var model = new DuAnViewModel();
        var results = Validate(model);

        results.Should().Contain(r => r.MemberNames.Contains("TENDUAN"));
    }

    [Fact]
    public void DuAnViewModel_Valid()
    {
        var model = new DuAnViewModel { TENDUAN = "Dự án A" };
        var results = Validate(model);

        results.Should().BeEmpty();
    }

    // ── XeViewModel ──

    [Fact]
    public void XeViewModel_Requires_BIENSO()
    {
        var model = new XeViewModel();
        var results = Validate(model);

        results.Should().Contain(r => r.MemberNames.Contains("BIENSO"));
    }

    [Fact]
    public void XeViewModel_Valid()
    {
        var model = new XeViewModel { BIENSO = "51A-12345" };
        var results = Validate(model);

        results.Should().BeEmpty();
    }

    // ── PhuGiaViewModel ──

    [Fact]
    public void PhuGiaViewModel_Requires_TENPG()
    {
        var model = new PhuGiaViewModel();
        var results = Validate(model);

        results.Should().Contain(r => r.MemberNames.Contains("TENPG"));
    }

    [Fact]
    public void PhuGiaViewModel_Valid()
    {
        var model = new PhuGiaViewModel { TENPG = "Phụ gia X" };
        var results = Validate(model);

        results.Should().BeEmpty();
    }

    // ── MacBeTongFormViewModel ──

    [Fact]
    public void MacBeTongFormViewModel_Requires_TenMacBeTong()
    {
        var model = new MacBeTongFormViewModel();
        var results = Validate(model);

        results.Should().Contain(r => r.MemberNames.Contains("TENMACBETONG"));
    }

    [Fact]
    public void MacBeTongFormViewModel_Valid()
    {
        var model = new MacBeTongFormViewModel
        {
            TENMACBETONG = "Mác 300",
            CUONGDO = 300,
            COTLIEUMAX = 25,
            DOSUT = "12±2",
            DONGIA = 1500000
        };
        var results = Validate(model);

        results.Should().BeEmpty();
    }

    [Fact]
    public void MacBeTongFormViewModel_Missing_Required_Fields()
    {
        var model = new MacBeTongFormViewModel { TENMACBETONG = "Mác 300" };
        var results = Validate(model);

        results.Should().HaveCount(4, "CUONGDO, COTLIEUMAX, DOSUT, DONGIA are all required");
    }

    // ── CuaVatLieuViewModel ──

    [Fact]
    public void CuaVatLieuViewModel_Valid()
    {
        var model = new CuaVatLieuViewModel
        {
            TENCUAVL = "Cửa cát",
            MALOAIVL = 1,
            HESOCHUYEN = 1.5,
            DONVITINH = "m3"
        };
        var results = Validate(model);

        results.Should().BeEmpty();
    }

    [Fact]
    public void CuaVatLieuViewModel_Missing_Required_Fields()
    {
        var model = new CuaVatLieuViewModel();
        var results = Validate(model);

        results.Should().HaveCount(4, "TENCUAVL, MALOAIVL, HESOCHUYEN, DONVITINH are all required");
    }

    // ── DatHangFormViewModel ──

    [Fact]
    public void DatHangFormViewModel_Defaults_Are_Valid()
    {
        var model = new DatHangFormViewModel();
        var results = Validate(model);

        results.Should().BeEmpty("DatHang fields are all optional");
        model.IsEdit.Should().BeFalse("default MADATHANG is 0, so IsEdit should be false");
    }

    // ── BusinessDashboardViewModel ──

    [Fact]
    public void BusinessDashboardViewModel_Defaults_AreCorrect()
    {
        var model = new BusinessDashboardViewModel();

        model.TotalM3.Should().Be(0);
        model.TotalBatches.Should().Be(0);
        model.TotalTickets.Should().Be(0);
        model.RecentBatches.Should().BeEmpty();
        model.HasStation.Should().BeFalse();
        model.StationName.Should().BeNull();
        model.SelectedDate.Should().Be(default);
    }

    [Fact]
    public void RecentBatchViewModel_Properties_SetCorrectly()
    {
        var time = new DateTime(2025, 6, 15, 8, 30, 0);
        var model = new RecentBatchViewModel
        {
            Time = time,
            Vehicle = "51A-12345",
            Customer = "Công ty TNHH ABC",
            Grade = "Mác 300",
            M3 = 7.5
        };

        model.Time.Should().Be(time);
        model.Vehicle.Should().Be("51A-12345");
        model.Customer.Should().Be("Công ty TNHH ABC");
        model.Grade.Should().Be("Mác 300");
        model.M3.Should().Be(7.5);
    }
}
