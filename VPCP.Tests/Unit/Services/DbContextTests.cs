using VPCP.Core.Entities;
using VPCP.Tests.Helpers;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace VPCP.Tests.Unit.Services;

public class DbContextTests : IDisposable
{
    private readonly TestDbFactory _db;

    public DbContextTests()
    {
        _db = new TestDbFactory();
    }

    [Fact]
    public async Task Tenant_Code_Is_Unique()
    {
        _db.Context.Tenants.Add(new Tenant { Name = "A", Code = "CODE1" });
        await _db.Context.SaveChangesAsync();

        // InMemory provider doesn't enforce unique indexes, so we test the model config
        var index = _db.Context.Model
            .FindEntityType(typeof(Tenant))!
            .GetIndexes()
            .FirstOrDefault(i => i.Properties.Any(p => p.Name == "Code"));

        index.Should().NotBeNull();
        index!.IsUnique.Should().BeTrue();
    }

    [Fact]
    public async Task SoftDelete_Filter_Hides_Deleted_Tenants()
    {
        _db.Context.Tenants.Add(new Tenant { Name = "Active", Code = "ACT", IsDeleted = false });
        _db.Context.Tenants.Add(new Tenant { Name = "Deleted", Code = "DEL", IsDeleted = true });
        await _db.Context.SaveChangesAsync();

        var tenants = await _db.Context.Tenants.ToListAsync();

        tenants.Should().HaveCount(1);
        tenants[0].Code.Should().Be("ACT");
    }

    [Fact]
    public async Task SoftDelete_Filter_Hides_Deleted_Groups()
    {
        _db.Context.Groups.Add(new AppGroup { Name = "Active Group", IsDeleted = false });
        _db.Context.Groups.Add(new AppGroup { Name = "Deleted Group", IsDeleted = true });
        await _db.Context.SaveChangesAsync();

        var groups = await _db.Context.Groups.ToListAsync();

        groups.Should().HaveCount(1);
        groups[0].Name.Should().Be("Active Group");
    }

    [Fact]
    public async Task User_Tenant_Relationship_Works()
    {
        var tenant = new Tenant { Name = "T", Code = "T1" };
        _db.Context.Tenants.Add(tenant);
        await _db.Context.SaveChangesAsync();

        var user = new AppUser
        {
            UserName = "u@t.com",
            Email = "u@t.com",
            FullName = "User",
            TenantId = tenant.Id
        };
        await _db.UserManager.CreateAsync(user, "Test@123");

        var loaded = await _db.Context.Users
            .Include(u => u.Tenant)
            .FirstAsync(u => u.Id == user.Id);

        loaded.Tenant.Should().NotBeNull();
        loaded.Tenant!.Code.Should().Be("T1");
    }

    [Fact]
    public async Task UserGroup_ManyToMany_Works()
    {
        var (tenant, user) = await _db.SeedTenantWithAdminAsync();

        var group = new AppGroup { Name = "Dev Team", TenantId = tenant.Id };
        _db.Context.Groups.Add(group);
        await _db.Context.SaveChangesAsync();

        _db.Context.UserGroups.Add(new AppUserGroup
        {
            UserId = user.Id,
            GroupId = group.Id
        });
        await _db.Context.SaveChangesAsync();

        var userGroups = await _db.Context.UserGroups
            .Where(ug => ug.UserId == user.Id)
            .Include(ug => ug.Group)
            .ToListAsync();

        userGroups.Should().HaveCount(1);
        userGroups[0].Group.Name.Should().Be("Dev Team");
    }

    [Fact]
    public async Task RolePermission_ManyToMany_Works()
    {
        await _db.SeedPermissionsAsync();

        var role = new AppRole { Name = "R1", NormalizedName = "R1" };
        await _db.RoleManager.CreateAsync(role);

        var perm = _db.Context.Permissions.First();
        _db.Context.RolePermissions.Add(new AppRolePermission
        {
            RoleId = role.Id,
            PermissionId = perm.Id
        });
        await _db.Context.SaveChangesAsync();

        var rp = await _db.Context.RolePermissions
            .Include(r => r.Permission)
            .Where(r => r.RoleId == role.Id)
            .ToListAsync();

        rp.Should().HaveCount(1);
        rp[0].Permission.Code.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public void AuditLog_Has_Index_On_Timestamp()
    {
        var entityType = _db.Context.Model.FindEntityType(typeof(AuditLog))!;
        var indexes = entityType.GetIndexes().ToList();

        indexes.Should().Contain(i => i.Properties.Any(p => p.Name == "Timestamp"));
    }

    public void Dispose() => _db.Dispose();
}
