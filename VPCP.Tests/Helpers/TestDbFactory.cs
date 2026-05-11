using VPCP.Core.Entities;
using VPCP.Infrastructure.Data;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace VPCP.Tests.Helpers;

/// <summary>
/// Creates a fresh InMemory AppDbContext with Identity services for each test.
/// Disposes cleanly after use.
/// </summary>
public class TestDbFactory : IDisposable
{
    public ServiceProvider ServiceProvider { get; }
    public AppDbContext Context { get; }
    public UserManager<AppUser> UserManager { get; }
    public RoleManager<AppRole> RoleManager { get; }

    public TestDbFactory()
    {
        var services = new ServiceCollection();

        var dbName = $"TestDb_{Guid.NewGuid()}";
        services.AddDbContext<AppDbContext>(opts =>
            opts.UseInMemoryDatabase(dbName));

        // DataProtection is required by Identity token providers in test context
        services.AddDataProtection();

        services.AddIdentityCore<AppUser>(opts =>
        {
            opts.Password.RequireDigit = false;
            opts.Password.RequireLowercase = false;
            opts.Password.RequireUppercase = false;
            opts.Password.RequireNonAlphanumeric = false;
            opts.Password.RequiredLength = 4;
            opts.User.RequireUniqueEmail = true;
        })
        .AddRoles<AppRole>()
        .AddEntityFrameworkStores<AppDbContext>()
        .AddDefaultTokenProviders();

        services.AddLogging();

        ServiceProvider = services.BuildServiceProvider();
        Context = ServiceProvider.GetRequiredService<AppDbContext>();
        UserManager = ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        RoleManager = ServiceProvider.GetRequiredService<RoleManager<AppRole>>();

        Context.Database.EnsureCreated();
    }

    /// <summary>
    /// Seed a tenant + admin user for tenant-scoped tests.
    /// Returns (tenant, user).
    /// </summary>
    public async Task<(Tenant tenant, AppUser admin)> SeedTenantWithAdminAsync(
        string tenantCode = "TEST", string adminEmail = "admin@test.com")
    {
        var tenant = new Tenant
        {
            Name = $"{tenantCode} Company",
            Code = tenantCode,
            IsActive = true
        };
        Context.Tenants.Add(tenant);
        await Context.SaveChangesAsync();

        // Grant ALL tenant-assignable permissions to the tenant
        var tenantPermCodes = VPCP.Core.Constants.PermissionCodes.TenantAssignable;
        var perms = await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions
            .ToListAsync(Context.Permissions.Where(p => tenantPermCodes.Contains(p.Code)));
        foreach (var p in perms)
        {
            Context.TenantPermissions.Add(new TenantPermission
            {
                TenantId = tenant.Id,
                PermissionId = p.Id,
                GrantedBy = "Test"
            });
        }
        await Context.SaveChangesAsync();

        var user = new AppUser
        {
            UserName = adminEmail,
            Email = adminEmail,
            FullName = $"{tenantCode} Admin",
            EmailConfirmed = true,
            IsActive = true,
            TenantId = tenant.Id
        };
        await UserManager.CreateAsync(user, "Test@123");

        return (tenant, user);
    }

    /// <summary>
    /// Seed system permissions from PermissionCodes constants.
    /// </summary>
    public async Task SeedPermissionsAsync()
    {
        var allCodes = typeof(VPCP.Core.Constants.PermissionCodes)
            .GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
            .Where(f => f.FieldType == typeof(string))
            .Select(f => (string)f.GetValue(null)!)
            .ToList();

        foreach (var code in allCodes)
        {
            var parts = code.Split('.');
            Context.Permissions.Add(new Permission
            {
                Code = code,
                Name = string.Join(" ", parts),
                Module = parts[0],
                DisplayOrder = allCodes.IndexOf(code)
            });
        }
        await Context.SaveChangesAsync();
    }

    public void Dispose()
    {
        Context.Database.EnsureDeleted();
        Context.Dispose();
        ServiceProvider.Dispose();
    }
}
