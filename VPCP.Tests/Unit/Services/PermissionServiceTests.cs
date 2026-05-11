using VPCP.Core.Constants;
using VPCP.Core.Entities;
using VPCP.Infrastructure.Services;
using VPCP.Tests.Helpers;
using FluentAssertions;
using Microsoft.Extensions.Caching.Memory;

namespace VPCP.Tests.Unit.Services;

public class PermissionServiceTests : IDisposable
{
    private readonly TestDbFactory _db;
    private readonly PermissionService _sut;

    public PermissionServiceTests()
    {
        _db = new TestDbFactory();
        var cache = new MemoryCache(new MemoryCacheOptions());
        _sut = new PermissionService(_db.Context, cache);
    }

    [Fact]
    public async Task GetUserPermissions_Returns_Empty_For_Unknown_User()
    {
        var perms = await _sut.GetUserPermissionsAsync(999999);

        perms.Should().BeEmpty();
    }

    [Fact]
    public async Task GetUserPermissions_Returns_DirectRole_Permissions()
    {
        // Arrange: create user, role, permission, link them
        await _db.SeedPermissionsAsync();

        var role = new AppRole { Name = "Editor", NormalizedName = "EDITOR" };
        await _db.RoleManager.CreateAsync(role);

        var viewPerm = _db.Context.Permissions.First(p => p.Code == PermissionCodes.UsersView);
        _db.Context.RolePermissions.Add(new AppRolePermission
        {
            RoleId = role.Id,
            PermissionId = viewPerm.Id
        });
        await _db.Context.SaveChangesAsync();

        var (_, user) = await _db.SeedTenantWithAdminAsync();
        await _db.UserManager.AddToRoleAsync(user, "Editor");

        // Act
        var perms = await _sut.GetUserPermissionsAsync(user.Id);

        // Assert
        perms.Should().Contain(PermissionCodes.UsersView);
    }

    [Fact]
    public async Task GetUserPermissions_Returns_GroupRole_Permissions()
    {
        // Arrange
        await _db.SeedPermissionsAsync();
        var (tenant, user) = await _db.SeedTenantWithAdminAsync();

        var role = new AppRole { Name = "Reviewer", NormalizedName = "REVIEWER" };
        await _db.RoleManager.CreateAsync(role);

        var perm = _db.Context.Permissions.First(p => p.Code == PermissionCodes.GroupsView);
        _db.Context.RolePermissions.Add(new AppRolePermission
        {
            RoleId = role.Id,
            PermissionId = perm.Id
        });

        var group = new AppGroup { Name = "QA Team", TenantId = tenant.Id };
        _db.Context.Groups.Add(group);
        await _db.Context.SaveChangesAsync();

        _db.Context.GroupRoles.Add(new AppGroupRole { GroupId = group.Id, RoleId = role.Id });
        _db.Context.UserGroups.Add(new AppUserGroup { UserId = user.Id, GroupId = group.Id });
        await _db.Context.SaveChangesAsync();

        // Act
        var perms = await _sut.GetUserPermissionsAsync(user.Id);

        // Assert
        perms.Should().Contain(PermissionCodes.GroupsView);
    }

    [Fact]
    public async Task SuperAdmin_Gets_All_Permissions()
    {
        // Arrange
        await _db.SeedPermissionsAsync();

        var saRole = new AppRole
        {
            Name = SystemRoles.SuperAdmin,
            NormalizedName = SystemRoles.SuperAdmin.ToUpperInvariant(),
            IsSystemRole = true
        };
        await _db.RoleManager.CreateAsync(saRole);

        var admin = new AppUser
        {
            UserName = "admin@cie.com",
            Email = "admin@cie.com",
            FullName = "Super Admin",
            EmailConfirmed = true,
            IsActive = true
        };
        await _db.UserManager.CreateAsync(admin, "Test@123");
        await _db.UserManager.AddToRoleAsync(admin, SystemRoles.SuperAdmin);

        // Act
        var perms = await _sut.GetUserPermissionsAsync(admin.Id);

        // Assert
        var totalPermissions = _db.Context.Permissions.Count();
        perms.Should().HaveCount(totalPermissions);
        perms.Should().Contain(PermissionCodes.TenantsCreate);
        perms.Should().Contain(PermissionCodes.UsersView);
    }

    [Fact]
    public async Task HasPermission_Returns_True_When_User_Has_Permission()
    {
        await _db.SeedPermissionsAsync();

        var role = new AppRole { Name = "TestRole", NormalizedName = "TESTROLE" };
        await _db.RoleManager.CreateAsync(role);

        var perm = _db.Context.Permissions.First(p => p.Code == PermissionCodes.DashboardView);
        _db.Context.RolePermissions.Add(new AppRolePermission
        {
            RoleId = role.Id,
            PermissionId = perm.Id
        });
        await _db.Context.SaveChangesAsync();

        var (_, user) = await _db.SeedTenantWithAdminAsync();
        await _db.UserManager.AddToRoleAsync(user, "TestRole");

        var result = await _sut.HasPermissionAsync(user.Id, PermissionCodes.DashboardView);

        result.Should().BeTrue();
    }

    [Fact]
    public async Task HasPermission_Returns_False_When_No_Permission()
    {
        await _db.SeedPermissionsAsync();
        var (_, user) = await _db.SeedTenantWithAdminAsync();

        var result = await _sut.HasPermissionAsync(user.Id, PermissionCodes.TenantsDelete);

        result.Should().BeFalse();
    }

    [Fact]
    public async Task Permissions_Are_Deduplicated_Across_DirectRoles_And_Groups()
    {
        // User has same permission via direct role AND group — should not be duplicated
        await _db.SeedPermissionsAsync();
        var (tenant, user) = await _db.SeedTenantWithAdminAsync();

        var role = new AppRole { Name = "SharedRole", NormalizedName = "SHAREDROLE" };
        await _db.RoleManager.CreateAsync(role);

        var perm = _db.Context.Permissions.First(p => p.Code == PermissionCodes.UsersView);
        _db.Context.RolePermissions.Add(new AppRolePermission { RoleId = role.Id, PermissionId = perm.Id });
        await _db.Context.SaveChangesAsync();

        // Direct role assignment
        await _db.UserManager.AddToRoleAsync(user, "SharedRole");

        // Group assignment (same role)
        var group = new AppGroup { Name = "Team", TenantId = tenant.Id };
        _db.Context.Groups.Add(group);
        await _db.Context.SaveChangesAsync();
        _db.Context.GroupRoles.Add(new AppGroupRole { GroupId = group.Id, RoleId = role.Id });
        _db.Context.UserGroups.Add(new AppUserGroup { UserId = user.Id, GroupId = group.Id });
        await _db.Context.SaveChangesAsync();

        var perms = await _sut.GetUserPermissionsAsync(user.Id);

        perms.Count(p => p == PermissionCodes.UsersView).Should().Be(1);
    }

    public void Dispose() => _db.Dispose();
}
