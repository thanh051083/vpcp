using VPCP.Core.Entities;
using FluentAssertions;

namespace VPCP.Tests.Unit.Entities;

public class TenantTests
{
    [Fact]
    public void New_Tenant_Has_Defaults()
    {
        var tenant = new Tenant();

        tenant.Id.Should().Be(0);
        tenant.CreatedAt.Should().BeCloseTo(DateTime.Now, TimeSpan.FromSeconds(5));
        tenant.IsActive.Should().BeTrue();
        tenant.IsDeleted.Should().BeFalse();
        tenant.Users.Should().BeEmpty();
        tenant.Groups.Should().BeEmpty();
        tenant.Roles.Should().BeEmpty();
    }

    [Fact]
    public void Tenant_Properties_Set_Correctly()
    {
        var tenant = new Tenant
        {
            Name = "Test Corp",
            Code = "TCORP",
            Description = "A test company",
            ContactEmail = "info@tcorp.com",
            ContactPhone = "+84123456789",
            Address = "123 Test St"
        };

        tenant.Name.Should().Be("Test Corp");
        tenant.Code.Should().Be("TCORP");
        tenant.Description.Should().Be("A test company");
        tenant.ContactEmail.Should().Be("info@tcorp.com");
    }
}

public class AppUserTests
{
    [Fact]
    public void New_User_Has_Defaults()
    {
        var user = new AppUser();

        user.IsActive.Should().BeTrue();
        user.CreatedAt.Should().BeCloseTo(DateTime.Now, TimeSpan.FromSeconds(5));
        user.TenantId.Should().BeNull();
        user.LastLoginAt.Should().BeNull();
        user.UserGroups.Should().BeEmpty();
    }

    [Fact]
    public void User_Can_Be_Assigned_To_Tenant()
    {
        var tenantId = 42;
        var user = new AppUser
        {
            FullName = "Test User",
            TenantId = tenantId
        };

        user.TenantId.Should().Be(tenantId);
    }

    [Fact]
    public void SuperAdmin_Has_No_Tenant()
    {
        var user = new AppUser
        {
            FullName = "Super Admin",
            TenantId = null
        };

        user.TenantId.Should().BeNull();
    }
}

public class PermissionTests
{
    [Fact]
    public void Permission_Properties()
    {
        var perm = new Permission
        {
            Code = "Users.Create",
            Name = "Users Create",
            Module = "Users",
            DisplayOrder = 1
        };

        perm.Code.Should().Be("Users.Create");
        perm.Module.Should().Be("Users");
        perm.IsDeleted.Should().BeFalse();
    }
}

public class AuditLogTests
{
    [Fact]
    public void AuditLog_Defaults()
    {
        var log = new AuditLog { Action = "Login" };

        log.Timestamp.Should().BeCloseTo(DateTime.Now, TimeSpan.FromSeconds(5));
        log.Action.Should().Be("Login");
        log.UserId.Should().BeNull();
        log.TenantId.Should().BeNull();
    }
}
