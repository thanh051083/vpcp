using VPCP.Infrastructure.Services;
using FluentAssertions;

namespace VPCP.Tests.Unit.Services;

public class TenantContextTests
{
    [Fact]
    public void Defaults_Are_Null()
    {
        var ctx = new TenantContext();

        ctx.TenantId.Should().BeNull();
        ctx.TenantName.Should().BeNull();
        ctx.IsSuperAdmin.Should().BeFalse();
        ctx.IsTenantAdmin.Should().BeFalse();
    }

    [Fact]
    public void SetTenant_Updates_Properties()
    {
        var ctx = new TenantContext();
        var id = 42;

        ctx.SetTenant(id, "Test Corp");

        ctx.TenantId.Should().Be(id);
        ctx.TenantName.Should().Be("Test Corp");
    }

    [Fact]
    public void SetSuperAdmin_Updates_Flag()
    {
        var ctx = new TenantContext();

        ctx.SetSuperAdmin(true);

        ctx.IsSuperAdmin.Should().BeTrue();
    }

    [Fact]
    public void SetTenant_Null_Clears_Values()
    {
        var ctx = new TenantContext();
        ctx.SetTenant(99, "Corp");
        ctx.SetTenant(null, null);

        ctx.TenantId.Should().BeNull();
        ctx.TenantName.Should().BeNull();
    }

    [Fact]
    public void SetTenantAdmin_Updates_Flag()
    {
        var ctx = new TenantContext();
        ctx.SetTenantAdmin(true);
        ctx.IsTenantAdmin.Should().BeTrue();
    }
}
