using VPCP.Core.Constants;
using VPCP.Infrastructure.Authorization;
using FluentAssertions;

namespace VPCP.Tests.Unit.Authorization;

public class HasPermissionAttributeTests
{
    [Fact]
    public void Creates_Policy_Name_With_Prefix()
    {
        var attr = new HasPermissionAttribute(PermissionCodes.UsersCreate);

        attr.Policy.Should().Be("Permission_Users.Create");
    }

    [Fact]
    public void Different_Permissions_Create_Different_Policies()
    {
        var attr1 = new HasPermissionAttribute(PermissionCodes.UsersCreate);
        var attr2 = new HasPermissionAttribute(PermissionCodes.TenantsView);

        attr1.Policy.Should().NotBe(attr2.Policy);
    }
}
