using VPCP.Core.Constants;
using VPCP.Core.Entities;
using VPCP.Core.Entities.Legacy;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace VPCP.Infrastructure.Data;

public static class DbSeeder
{
    // ── CLI entry point ──

    /// <summary>
    /// Handle CLI commands: --migrate, --seed, --fixup, --dbinit (all three).
    /// Returns 0 on success.
    /// Usage:
    ///   dotnet run -- --migrate       Apply pending EF migrations
    ///   dotnet run -- --seed          Seed initial data (permissions, roles, admin, demo)
    ///   dotnet run -- --fixup         Clean stale data, migrate old roles, ensure tenant permissions
    ///   dotnet run -- --dbinit        Run all: migrate + seed + fixup
    /// </summary>
    public static async Task<int> RunCliAsync(IServiceProvider services, string[] args)
    {
        var logger = services.GetRequiredService<ILogger<AppDbContext>>();
        var context = services.GetRequiredService<AppDbContext>();

        var commands = args.Where(a => a.StartsWith("--")).Select(a => a.ToLowerInvariant()).ToHashSet();

        if (commands.Contains("--help"))
        {
            Console.WriteLine("VPCP Database CLI:");
            Console.WriteLine("  --migrate   Apply pending EF migrations");
            Console.WriteLine("  --seed      Seed initial data (first run only)");
            Console.WriteLine("  --fixup     Clean stale data, fix roles, ensure tenant permissions");
            Console.WriteLine("  --dbinit    Run all: migrate + seed + fixup");
            Console.WriteLine("  --reseed    Delete ALL data and reseed from scratch (destructive!)");
            return 0;
        }

        var runAll = commands.Contains("--dbinit");

        if (runAll || commands.Contains("--migrate"))
        {
            logger.LogInformation("── Applying migrations ──");
            await MigrateAsync(context, logger);
        }

        if (runAll || commands.Contains("--seed"))
        {
            logger.LogInformation("── Seeding data ──");
            var userManager = services.GetRequiredService<UserManager<AppUser>>();
            var roleManager = services.GetRequiredService<RoleManager<AppRole>>();
            await SeedIfEmptyAsync(context, userManager, roleManager, logger);
        }

        if (commands.Contains("--reseed"))
        {
            logger.LogInformation("── Reseed: deleting all data and reseeding ──");
            await DeleteAllDataAsync(context, logger);
            var userManager = services.GetRequiredService<UserManager<AppUser>>();
            var roleManager = services.GetRequiredService<RoleManager<AppRole>>();
            await SeedPermissionsAsync(context, logger);
            await EnsureSystemRolesAsync(roleManager, logger);
            await SeedSuperAdminAsync(userManager, context, logger);
            await SeedDemoTenantAsync(context, userManager, logger);
            await SeedLoaivlAsync(context, logger);
            await SeedDemoBusinessDataAsync(context, logger);
            logger.LogInformation("── Reseed complete ──");
            return 0;
        }

        if (runAll || commands.Contains("--fixup"))
        {
            logger.LogInformation("── Running fixups ──");
            var roleManager = services.GetRequiredService<RoleManager<AppRole>>();
            await RunFixupsAsync(context, roleManager, logger);
        }

        logger.LogInformation("── Done ──");
        return 0;
    }

    // ── Individual operations ──

    public static async Task MigrateAsync(AppDbContext context, ILogger logger)
    {
        var pending = await context.Database.GetPendingMigrationsAsync();
        if (pending.Any())
        {
            await context.Database.MigrateAsync();
            logger.LogInformation("Applied {Count} migration(s)", pending.Count());
        }
        else
        {
            logger.LogInformation("No pending migrations");
        }
    }

    public static async Task SeedIfEmptyAsync(AppDbContext context,
        UserManager<AppUser> userManager, RoleManager<AppRole> roleManager, ILogger logger)
    {
        if (await context.Permissions.AnyAsync())
        {
            logger.LogInformation("Database already has data, skipping seed");
            return;
        }

        await SeedPermissionsAsync(context, logger);
        await EnsureSystemRolesAsync(roleManager, logger);
        await SeedSuperAdminAsync(userManager, context, logger);
        await SeedDemoTenantAsync(context, userManager, logger);
        await SeedLoaivlAsync(context, logger);
    }

    public static async Task RunFixupsAsync(AppDbContext context,
        RoleManager<AppRole> roleManager, ILogger logger)
    {
        await CleanupStalePermissionsAsync(context, logger);
        await EnsureMissingPermissionsAsync(context, logger);
        await EnsureSystemRolesAsync(roleManager, logger);
        await EnsureSuperAdminHasAllPermissionsAsync(context, logger);
        await EnsureTenantPermissionsAsync(context, logger);
        await CleanupObsoleteRolesAsync(context, logger);
        await SeedLoaivlAsync(context, logger);
        await SeedDocxPlaceholdersAsync(context, logger);
    }

    // ── Seed methods ──

    private static async Task SeedPermissionsAsync(AppDbContext context, ILogger logger)
    {
        var allCodes = GetAllPermissionCodes();
        foreach (var code in allCodes)
        {
            var parts = code.Split('.');
            context.Permissions.Add(new Permission
            {
                Code = code, Name = string.Join(" ", parts),
                Module = parts[0], DisplayOrder = allCodes.IndexOf(code)
            });
        }
        await context.SaveChangesAsync();
        logger.LogInformation("Seeded {Count} permissions", allCodes.Count);
    }

    private static async Task SeedSuperAdminAsync(UserManager<AppUser> userManager,
        AppDbContext context, ILogger logger)
    {
        const string email = "admin@vpcp.com";
        if (await userManager.FindByEmailAsync(email) != null) return;

        var admin = new AppUser
        {
            UserName = email, Email = email, FullName = "VPCP Super Admin",
            EmailConfirmed = true, IsActive = true
        };
        var result = await userManager.CreateAsync(admin, "Admin@123");
        if (result.Succeeded)
        {
            await userManager.AddToRoleAsync(admin, SystemRoles.SuperAdmin);
            var saRole = await context.Roles.FirstAsync(r => r.Name == SystemRoles.SuperAdmin);
            foreach (var perm in await context.Permissions.ToListAsync())
                context.RolePermissions.Add(new AppRolePermission { RoleId = saRole.Id, PermissionId = perm.Id });
            await context.SaveChangesAsync();
            logger.LogInformation("Created super admin: {Email}", email);
        }
    }

    private static async Task SeedDemoTenantAsync(AppDbContext context,
        UserManager<AppUser> userManager, ILogger logger)
    {
        if (await context.Tenants.AnyAsync(t => t.Code == "DEMO")) return;

        var tenant = new Tenant
        {
            Name = "Demo Company", Code = "DEMO",
            Description = "Khách hàng demo", ContactEmail = "admin@demo.com", IsActive = true
        };
        context.Tenants.Add(tenant);
        await context.SaveChangesAsync();

        var tenantPerms = await context.Permissions
            .Where(p => PermissionCodes.TenantAssignable.Contains(p.Code)).ToListAsync();
        foreach (var perm in tenantPerms)
            context.TenantPermissions.Add(new TenantPermission
                { TenantId = tenant.Id, PermissionId = perm.Id, GrantedBy = "System" });
        await context.SaveChangesAsync();

        var user = new AppUser
        {
            UserName = "admin@demo.com", Email = "admin@demo.com", FullName = "Demo Admin",
            EmailConfirmed = true, IsActive = true, TenantId = tenant.Id
        };
        var result = await userManager.CreateAsync(user, "Demo@123");
        if (result.Succeeded)
        {
            await userManager.AddToRoleAsync(user, SystemRoles.TenantAdmin);
            logger.LogInformation("Created demo tenant with admin: admin@demo.com");
        }
    }

    private static async Task SeedLoaivlAsync(AppDbContext context, ILogger logger)
    {
        if (await context.McLoaivls.AnyAsync()) return;

        context.McLoaivls.AddRange(
            new McLoaivl { TENLOAIVL = "CÁT", COPHAIPHUGIA = false },
            new McLoaivl { TENLOAIVL = "ĐÁ", COPHAIPHUGIA = false },
            new McLoaivl { TENLOAIVL = "XI MĂNG", COPHAIPHUGIA = false },
            new McLoaivl { TENLOAIVL = "NƯỚC", COPHAIPHUGIA = false },
            new McLoaivl { TENLOAIVL = "PHỤ GIA", COPHAIPHUGIA = true }
        );
        await context.SaveChangesAsync();
        logger.LogInformation("Seeded {Count} loại vật liệu", 5);
    }

    internal static async Task SeedDocxPlaceholdersAsync(AppDbContext context, ILogger logger)
    {
        if (await context.DocxPlaceholders.AnyAsync()) return;  // idempotent guard

        context.DocxPlaceholders.AddRange(
            // ── Scalar fields (IsCollection = false) ──
            new DocxPlaceholder { FieldName = "ten_khach_hang",    Description = "Tên khách hàng đặt hàng",      DataSource = "McLsdathang.TENKHACHHANG",   FormatHint = "text"       },
            new DocxPlaceholder { FieldName = "ten_du_an",         Description = "Tên dự án",                    DataSource = "McLsdathang.TENDUAN",         FormatHint = "text"       },
            new DocxPlaceholder { FieldName = "dia_diem_xd",       Description = "Địa điểm xây dựng",            DataSource = "McLsdathang.DIADIEMXD",       FormatHint = "text"       },
            new DocxPlaceholder { FieldName = "ten_hang_muc",      Description = "Tên hạng mục",                 DataSource = "McLsdathang.TENHANGMUC",      FormatHint = "text"       },
            new DocxPlaceholder { FieldName = "met_khoi_dat_hang", Description = "Khối lượng đặt hàng (m³)",     DataSource = "McLsdathang.METKHOIDATHANG",  FormatHint = "N2"         },
            new DocxPlaceholder { FieldName = "met_khoi_tich_luy", Description = "Khối lượng tích lũy (m³)",     DataSource = "McLsdathang.METKHOITICHLUY",  FormatHint = "N2"         },
            new DocxPlaceholder { FieldName = "tong_so_phieu",     Description = "Tổng số phiếu trong đơn hàng", DataSource = "McLsdathang.TONGSOPHIEU",     FormatHint = "int"        },
            new DocxPlaceholder { FieldName = "bien_so",           Description = "Biển số xe",                   DataSource = "McLstron.BIENSO",             FormatHint = "text"       },
            new DocxPlaceholder { FieldName = "ten_lai_xe",        Description = "Tên lái xe",                   DataSource = "McLstron.TENLAIXE",           FormatHint = "text"       },
            new DocxPlaceholder { FieldName = "ngay_tron",         Description = "Ngày trộn",                    DataSource = "McLstron.NGAYTRON",           FormatHint = "dd/MM/yyyy" },
            new DocxPlaceholder { FieldName = "gio_bat_dau",       Description = "Giờ bắt đầu trộn",             DataSource = "McLstron.GIOBATDAU",          FormatHint = "HH:mm"      },
            new DocxPlaceholder { FieldName = "gio_xong",          Description = "Giờ xong trộn",                DataSource = "McLstron.GIOXONG",            FormatHint = "HH:mm"      },
            new DocxPlaceholder { FieldName = "ma_phieu",          Description = "Mã phiếu (STTLSTRON)",         DataSource = "McLstron.STTLSTRON",          FormatHint = "int"        },
            new DocxPlaceholder { FieldName = "ma_lstron",         Description = "Mã lần sản xuất",              DataSource = "McLstron.MALSTRON",           FormatHint = "int"        },
            new DocxPlaceholder { FieldName = "so_phieu",          Description = "Số phiếu",                     DataSource = "McLstron.SOPHIEU",            FormatHint = "int"        },
            new DocxPlaceholder { FieldName = "ten_mac_be_tong",   Description = "Tên mác bê tông",              DataSource = "McLstron.TENMACBETONG",       FormatHint = "text"       },
            new DocxPlaceholder { FieldName = "cuong_do",          Description = "Cường độ",                     DataSource = "McLstron.CUONGDO",            FormatHint = "int"        },
            new DocxPlaceholder { FieldName = "cot_lieu_max",      Description = "Cốt liệu max",                 DataSource = "McLstron.COTLIEUMAX",         FormatHint = "int"        },
            new DocxPlaceholder { FieldName = "do_sut",            Description = "Độ sụt",                       DataSource = "McLstron.DOSUT",              FormatHint = "text"       },
            new DocxPlaceholder { FieldName = "ten_tram",          Description = "Tên trạm trộn",                DataSource = "McTramtron.TENTRAM",          FormatHint = "text"       },
            new DocxPlaceholder { FieldName = "ten_phu_gia",       Description = "Tên phụ gia",                  DataSource = "Computed (join McPhugia)",     FormatHint = "text"       },
            new DocxPlaceholder { FieldName = "dia_chi",           Description = "Địa chỉ khách hàng",           DataSource = "McLsdathang.DIACHI",          FormatHint = "text"       },
            new DocxPlaceholder { FieldName = "ma_dat_hang",       Description = "Mã đơn đặt hàng",              DataSource = "McLsdathang.MADATHANG",       FormatHint = "int"        },
            new DocxPlaceholder { FieldName = "ngay_dat_hang",     Description = "Ngày đặt hàng",                DataSource = "McLsdathang.NGAYDATHANG",     FormatHint = "dd/MM/yyyy" },
            new DocxPlaceholder { FieldName = "ten_van_hanh",      Description = "Tên người vận hành trạm",      DataSource = "McLstron.USERNAME",           FormatHint = "text"       },
            new DocxPlaceholder { FieldName = "bang_cua_ngang",    Description = "Bảng cửa vật liệu ngang (OpenXml tự build, đặt trong paragraph)", DataSource = "Computed (GateTotals)", FormatHint = "table" },
            // ── Collection item fields (IsCollection = true — used inside table row templates) ──
            new DocxPlaceholder { FieldName = "DanhSachCua.ten_cua",         Description = "Tên cửa vật liệu (bảng lặp GateTotals)",  DataSource = "GateTotalViewModel.TENCUAVL",      FormatHint = "text", IsCollection = true },
            new DocxPlaceholder { FieldName = "DanhSachCua.so_luong_thucte", Description = "Số lượng thực tế (bảng lặp GateTotals)",  DataSource = "GateTotalViewModel.SOLUONGTHUCTE", FormatHint = "N2",   IsCollection = true },
            new DocxPlaceholder { FieldName = "DanhSachMe.stt_me_tron",      Description = "Số thứ tự mẻ trộn (bảng lặp Batches)",    DataSource = "BatchDetailViewModel.SOTTMETRON",  FormatHint = "int",  IsCollection = true },
            new DocxPlaceholder { FieldName = "DanhSachMe.m3_me_tron",       Description = "Thể tích mẻ trộn m³ (bảng lặp Batches)",  DataSource = "BatchDetailViewModel.M3METRON",    FormatHint = "N2",   IsCollection = true },
            // ── Fixed-position gate keys (cua_1..cua_30, sorted by MACUAVL) ──
            new DocxPlaceholder { FieldName = "cua_N",     Description = "Số lượng thực tế cửa N (N=1..30, trả về rỗng nếu không có)", DataSource = "GateTotals[N-1].SOLUONGTHUCTE", FormatHint = "N2"   },
            new DocxPlaceholder { FieldName = "cua_N_ten", Description = "Tên cửa vật liệu N (N=1..30, trả về rỗng nếu không có)",    DataSource = "GateTotals[N-1].TENCUAVL",      FormatHint = "text" }
        );
        await context.SaveChangesAsync();
        logger.LogInformation("Seeded {Count} DocxPlaceholders", 32);
    }

    // ── Fixup methods (idempotent) ──

    private static async Task EnsureSystemRolesAsync(RoleManager<AppRole> roleManager, ILogger logger)
    {
        var roles = new[]
        {
            (SystemRoles.SuperAdmin, "Quản trị viên hệ thống VPCP — toàn quyền"),
            (SystemRoles.TenantAdmin, "Quản trị viên khách hàng — toàn quyền trong phạm vi tenant")
        };
        foreach (var (name, desc) in roles)
        {
            if (!await roleManager.RoleExistsAsync(name))
            {
                await roleManager.CreateAsync(new AppRole { Name = name, Description = desc, IsSystemRole = true });
                logger.LogInformation("Created system role: {Role}", name);
            }
        }
    }

    /// <summary>
    /// Add any new permissions defined in code that don't exist in DB yet.
    /// Handles the case where a developer adds a new PermissionCode and runs --fixup.
    /// </summary>
    private static async Task EnsureMissingPermissionsAsync(AppDbContext context, ILogger logger)
    {
        var allCodes = GetAllPermissionCodes();
        var existingCodes = await context.Permissions.IgnoreQueryFilters()
            .Select(p => p.Code).ToListAsync();
        var missing = allCodes.Where(c => !existingCodes.Contains(c)).ToList();

        if (missing.Count > 0)
        {
            foreach (var code in missing)
            {
                var parts = code.Split('.');
                context.Permissions.Add(new Permission
                {
                    Code = code, Name = string.Join(" ", parts),
                    Module = parts[0], DisplayOrder = allCodes.IndexOf(code)
                });
            }
            await context.SaveChangesAsync();
            logger.LogInformation("Added {Count} new permission(s): {Codes}",
                missing.Count, string.Join(", ", missing));
        }
    }

    /// <summary>
    /// Ensure the SuperAdmin role has ALL permissions (including newly added ones).
    /// </summary>
    private static async Task EnsureSuperAdminHasAllPermissionsAsync(AppDbContext context, ILogger logger)
    {
        var saRole = await context.Roles.FirstOrDefaultAsync(r => r.Name == SystemRoles.SuperAdmin && r.IsSystemRole);
        if (saRole == null) return;

        var allPermIds = await context.Permissions.Select(p => p.Id).ToListAsync();
        var existingPermIds = await context.RolePermissions
            .Where(rp => rp.RoleId == saRole.Id)
            .Select(rp => rp.PermissionId).ToListAsync();

        var missing = allPermIds.Except(existingPermIds).ToList();
        if (missing.Count > 0)
        {
            foreach (var permId in missing)
                context.RolePermissions.Add(new AppRolePermission { RoleId = saRole.Id, PermissionId = permId });
            await context.SaveChangesAsync();
            logger.LogInformation("Granted {Count} new permission(s) to SuperAdmin", missing.Count);
        }
    }

    private static async Task EnsureTenantPermissionsAsync(AppDbContext context, ILogger logger)
    {
        var tenants = await context.Tenants.ToListAsync();
        var tenantPermEntities = await context.Permissions
            .Where(p => PermissionCodes.TenantAssignable.Contains(p.Code)).ToListAsync();

        foreach (var tenant in tenants)
        {
            var existingPermIds = await context.TenantPermissions
                .Where(tp => tp.TenantId == tenant.Id)
                .Select(tp => tp.PermissionId).ToListAsync();

            var missing = tenantPermEntities
                .Where(p => !existingPermIds.Contains(p.Id)).ToList();

            if (missing.Count > 0)
            {
                foreach (var perm in missing)
                    context.TenantPermissions.Add(new TenantPermission
                        { TenantId = tenant.Id, PermissionId = perm.Id, GrantedBy = "System (auto-fix)" });
                logger.LogInformation("Granted {Count} missing permission(s) to tenant '{Name}'",
                    missing.Count, tenant.Name);
            }
        }
        await context.SaveChangesAsync();
    }

    private static async Task CleanupObsoleteRolesAsync(AppDbContext context, ILogger logger)
    {
        var obsoleteNames = new[] { "TenantUser" };
        foreach (var name in obsoleteNames)
        {
            var role = await context.Roles.FirstOrDefaultAsync(r => r.Name == name);
            if (role == null) continue;

            var userIds = await context.UserRoles.Where(ur => ur.RoleId == role.Id)
                .Select(ur => ur.UserId).ToListAsync();

            if (userIds.Count > 0)
            {
                var taRole = await context.Roles.FirstOrDefaultAsync(r =>
                    r.Name == SystemRoles.TenantAdmin && r.IsSystemRole);
                if (taRole != null)
                {
                    context.UserRoles.RemoveRange(
                        await context.UserRoles.Where(ur => ur.RoleId == role.Id).ToListAsync());
                    foreach (var uid in userIds)
                    {
                        if (!await context.UserRoles.AnyAsync(ur => ur.UserId == uid && ur.RoleId == taRole.Id))
                            context.UserRoles.Add(new IdentityUserRole<int> { UserId = uid, RoleId = taRole.Id });
                    }
                    logger.LogInformation("Migrated {Count} users from '{Old}' to '{New}'",
                        userIds.Count, name, SystemRoles.TenantAdmin);
                }
            }

            context.RolePermissions.RemoveRange(
                await context.RolePermissions.Where(rp => rp.RoleId == role.Id).ToListAsync());
            context.Roles.Remove(role);
            logger.LogInformation("Removed obsolete role: {Name}", name);
        }

        // Clean GUID-prefixed roles
        var guidRoles = await context.Roles
            .Where(r => !r.IsSystemRole && r.Name != null && r.Name.Length > 36 &&
                        r.Name.Substring(8, 1) == "-" && r.Name.Substring(13, 1) == "-")
            .ToListAsync();
        foreach (var r in guidRoles)
        {
            var users = await context.UserRoles.CountAsync(ur => ur.RoleId == r.Id);
            if (users == 0)
            {
                context.RolePermissions.RemoveRange(
                    await context.RolePermissions.Where(rp => rp.RoleId == r.Id).ToListAsync());
                context.Roles.Remove(r);
                logger.LogInformation("Removed GUID-prefixed role: {Name}", r.Name);
            }
            else
            {
                var clean = r.Name!.Substring(37).TrimStart('_');
                r.Name = clean;
                r.NormalizedName = clean.ToUpperInvariant();
                logger.LogInformation("Renamed '{Old}' → '{New}'", r.Name, clean);
            }
        }

        await context.SaveChangesAsync();
    }

    private static async Task CleanupStalePermissionsAsync(AppDbContext context, ILogger logger)
    {
        var validCodes = GetAllPermissionCodes().ToHashSet();
        var stale = await context.Permissions.IgnoreQueryFilters()
            .Where(p => !validCodes.Contains(p.Code)).ToListAsync();

        if (stale.Count > 0)
        {
            var ids = stale.Select(p => p.Id).ToList();
            context.RolePermissions.RemoveRange(
                await context.RolePermissions.IgnoreQueryFilters()
                    .Where(rp => ids.Contains(rp.PermissionId)).ToListAsync());
            context.TenantPermissions.RemoveRange(
                await context.TenantPermissions.Where(tp => ids.Contains(tp.PermissionId)).ToListAsync());
            context.Permissions.RemoveRange(stale);
            await context.SaveChangesAsync();
            logger.LogInformation("Removed {Count} stale permission(s): {Codes}",
                stale.Count, string.Join(", ", stale.Select(p => p.Code)));
        }
    }

    private static List<string> GetAllPermissionCodes() =>
        typeof(PermissionCodes)
            .GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
            .Where(f => f.FieldType == typeof(string))
            .Select(f => (string)f.GetValue(null)!)
            .ToList();

    // ── Reseed support ──

    private static async Task DeleteAllDataAsync(AppDbContext context, ILogger logger)
    {
        // Delete in FK-safe order (children first)
        // Reporting/log tables (phiếu xuất, thống kê, batches)
        await context.Database.ExecuteSqlRawAsync("DELETE FROM MC_LSCHITIETMETRONLSCUAVL");
        await context.Database.ExecuteSqlRawAsync("DELETE FROM MC_LSCHITIETMETRON");
        await context.Database.ExecuteSqlRawAsync("DELETE FROM MC_LSTRONLSCUAVL");
        await context.Database.ExecuteSqlRawAsync("DELETE FROM MC_LSTRON");
        await context.Database.ExecuteSqlRawAsync("DELETE FROM MC_LSDATHANG");
        await context.Database.ExecuteSqlRawAsync("DELETE FROM MC_LSCUAVL");
        // Business data
        await context.Database.ExecuteSqlRawAsync("DELETE FROM MC_SOLUONGVL");
        await context.Database.ExecuteSqlRawAsync("DELETE FROM MC_DATHANGTRAMTRON");
        await context.Database.ExecuteSqlRawAsync("DELETE FROM MC_DATHANG");
        await context.Database.ExecuteSqlRawAsync("DELETE FROM MC_MACBETONG");
        await context.Database.ExecuteSqlRawAsync("DELETE FROM MC_CUAVL");
        await context.Database.ExecuteSqlRawAsync("DELETE FROM MC_DUAN");
        await context.Database.ExecuteSqlRawAsync("DELETE FROM MC_PHUGIA");
        await context.Database.ExecuteSqlRawAsync("DELETE FROM MC_XE");
        await context.Database.ExecuteSqlRawAsync("DELETE FROM MC_KHACHHANG");
        await context.Database.ExecuteSqlRawAsync("DELETE FROM MC_LOAIVL");
        await context.Database.ExecuteSqlRawAsync("DELETE FROM MC_TRAMTRON");

        // Identity & permissions (use actual table names from migration)
        await context.Database.ExecuteSqlRawAsync("DELETE FROM AppUserRoles");
        await context.Database.ExecuteSqlRawAsync("DELETE FROM AppUserClaims");
        await context.Database.ExecuteSqlRawAsync("DELETE FROM AppUserLogins");
        await context.Database.ExecuteSqlRawAsync("DELETE FROM AppUserTokens");
        await context.Database.ExecuteSqlRawAsync("DELETE FROM TenantPermissions");
        await context.Database.ExecuteSqlRawAsync("DELETE FROM RolePermissions");
        await context.Database.ExecuteSqlRawAsync("DELETE FROM UserGroups");
        await context.Database.ExecuteSqlRawAsync("DELETE FROM GroupRoles");
        await context.Database.ExecuteSqlRawAsync("DELETE FROM Groups");
        await context.Database.ExecuteSqlRawAsync("DELETE FROM AppRoleClaims");
        await context.Database.ExecuteSqlRawAsync("DELETE FROM AppUsers");
        await context.Database.ExecuteSqlRawAsync("DELETE FROM AppRoles");
        await context.Database.ExecuteSqlRawAsync("DELETE FROM Permissions");
        await context.Database.ExecuteSqlRawAsync("DELETE FROM Tenants");
        await context.Database.ExecuteSqlRawAsync("DELETE FROM AuditLogs");
        await context.Database.ExecuteSqlRawAsync("DELETE FROM ErrorLogs");
        await context.Database.ExecuteSqlRawAsync("DELETE FROM SystemSettings");

        // Reseed identity columns
        await context.Database.ExecuteSqlRawAsync("DBCC CHECKIDENT ('MC_LSTRON', RESEED, 0)");
        await context.Database.ExecuteSqlRawAsync("DBCC CHECKIDENT ('MC_LSCHITIETMETRON', RESEED, 0)");
        await context.Database.ExecuteSqlRawAsync("DBCC CHECKIDENT ('MC_LSDATHANG', RESEED, 0)");
        await context.Database.ExecuteSqlRawAsync("DBCC CHECKIDENT ('MC_LSCUAVL', RESEED, 0)");
        await context.Database.ExecuteSqlRawAsync("DBCC CHECKIDENT ('MC_TRAMTRON', RESEED, 0)");
        await context.Database.ExecuteSqlRawAsync("DBCC CHECKIDENT ('MC_CUAVL', RESEED, 0)");
        await context.Database.ExecuteSqlRawAsync("DBCC CHECKIDENT ('MC_MACBETONG', RESEED, 0)");
        await context.Database.ExecuteSqlRawAsync("DBCC CHECKIDENT ('MC_DATHANG', RESEED, 0)");
        await context.Database.ExecuteSqlRawAsync("DBCC CHECKIDENT ('MC_DUAN', RESEED, 0)");
        await context.Database.ExecuteSqlRawAsync("DBCC CHECKIDENT ('MC_PHUGIA', RESEED, 0)");
        await context.Database.ExecuteSqlRawAsync("DBCC CHECKIDENT ('MC_XE', RESEED, 0)");
        await context.Database.ExecuteSqlRawAsync("DBCC CHECKIDENT ('MC_KHACHHANG', RESEED, 0)");
        await context.Database.ExecuteSqlRawAsync("DBCC CHECKIDENT ('MC_LOAIVL', RESEED, 0)");
        await context.Database.ExecuteSqlRawAsync("DBCC CHECKIDENT ('AppUsers', RESEED, 0)");
        await context.Database.ExecuteSqlRawAsync("DBCC CHECKIDENT ('AppRoles', RESEED, 0)");
        await context.Database.ExecuteSqlRawAsync("DBCC CHECKIDENT ('Tenants', RESEED, 0)");

        logger.LogInformation("Deleted all data and reset identity columns");
    }

    /// <summary>
    /// Seed full demo business data showing relationships across all tables.
    /// Requires: Tenant "DEMO" exists, MC_LOAIVL seeded, admin user exists.
    /// </summary>
    private static async Task SeedDemoBusinessDataAsync(AppDbContext context, ILogger logger)
    {
        var tenant = await context.Tenants.FirstAsync(t => t.Code == "DEMO");
        var tenantId = tenant.Id;

        // ── 2 Trạm trộn ──
        var tram1 = new McTramtron
        {
            TENTRAM = "Trạm Thủ Đức", DIADIEM = "Quận Thủ Đức, TP.HCM",
            SDT = "028-1234-5678", CONGSUAT = "60 m³/h", SOTRAM = 1,
            INPHIEUCP = true, TONTAI = true, MACHUTRAM = tenantId
        };
        var tram2 = new McTramtron
        {
            TENTRAM = "Trạm Bình Dương", DIADIEM = "TP. Thuận An, Bình Dương",
            SDT = "0274-123-456", CONGSUAT = "90 m³/h", SOTRAM = 2,
            INPHIEUCP = true, TONTAI = true, MACHUTRAM = tenantId
        };
        context.McTramtrons.AddRange(tram1, tram2);
        await context.SaveChangesAsync();
        logger.LogInformation("Seeded 2 trạm trộn");

        // ── Cửa vật liệu (9 cửa mỗi trạm) ──
        var loaivls = await context.McLoaivls.ToDictionaryAsync(l => l.TENLOAIVL!, l => l.MALOAIVL);
        var defaultGates = new[]
        {
            ("Cửa cát 1", "CÁT", 1.0, "m3"), ("Cửa cát 2", "CÁT", 1.0, "m3"),
            ("Cửa đá 1", "ĐÁ", 1.0, "m3"), ("Cửa đá 2", "ĐÁ", 1.0, "m3"),
            ("Cửa xi măng 1", "XI MĂNG", 1.0, "kg"), ("Cửa xi măng 2", "XI MĂNG", 1.0, "kg"),
            ("Cửa nước", "NƯỚC", 1.0, "lít"),
            ("Cửa phụ gia 1", "PHỤ GIA", 1.0, "kg"), ("Cửa phụ gia 2", "PHỤ GIA", 1.0, "kg")
        };

        foreach (var tram in new[] { tram1, tram2 })
        {
            int stt = 1;
            foreach (var (ten, loai, heso, dv) in defaultGates)
            {
                loaivls.TryGetValue(loai, out var maloai);
                context.McCuavls.Add(new McCuavl
                {
                    MATRAM = tram.MATRAM, STTCUAVL = stt++, TENCUAVL = ten,
                    MALOAIVL = maloai > 0 ? maloai : null,
                    HESOCHUYEN = heso, DONVITINH = dv
                });
            }
        }
        await context.SaveChangesAsync();
        logger.LogInformation("Seeded 18 cửa vật liệu (9 per trạm)");

        // ── Khách hàng (3 per trạm) ──
        var khList = new[]
        {
            (tram1.MATRAM, "Công ty TNHH Xây dựng Hoàng Phát", 1),
            (tram1.MATRAM, "CTCP Bê tông Đông Nam", 2),
            (tram1.MATRAM, "Công ty TNHH Kiến trúc An Phú", 3),
            (tram2.MATRAM, "Công ty Xây dựng Bình Dương", 1),
            (tram2.MATRAM, "CTCP Đầu tư Phú Mỹ", 2),
            (tram2.MATRAM, "Công ty TNHH Thành Đạt", 3),
        };
        var khEntities = new List<McKhachhang>();
        foreach (var (matram, ten, ma) in khList)
        {
            var kh = new McKhachhang
            {
                TENKHACHHANG = ten, MAKHACHHANG = ma,
                DIACHI = $"Địa chỉ {ten}",
                MATRAM = matram, MACHUTRAM = tenantId
            };
            context.McKhachhangs.Add(kh);
            khEntities.Add(kh);
        }
        await context.SaveChangesAsync();
        logger.LogInformation("Seeded 6 khách hàng");

        // ── Dự án (2 per trạm) ──
        var daList = new[]
        {
            (tram1.MATRAM, "Chung cư Sky Garden", "Tầng 1-5", "Quận 7, TP.HCM", 1),
            (tram1.MATRAM, "Cầu vượt Ngã tư Thủ Đức", null as string, "Thủ Đức, TP.HCM", 2),
            (tram2.MATRAM, "Khu công nghiệp VSIP II", "Nhà xưởng A", "Thuận An, Bình Dương", 1),
            (tram2.MATRAM, "Đường nội bộ KCN Mỹ Phước", null as string, "Bến Cát, Bình Dương", 2),
        };
        var daEntities = new List<McDuan>();
        foreach (var (matram, ten, hangmuc, diadiem, ma) in daList)
        {
            var da = new McDuan
            {
                TENDUAN = ten, TENHANGMUC = hangmuc, DIADIEMXD = diadiem,
                MADA = ma, MATRAM = matram
            };
            context.McDuans.Add(da);
            daEntities.Add(da);
        }
        await context.SaveChangesAsync();
        logger.LogInformation("Seeded 4 dự án");

        // ── Phụ gia (2 per trạm) ──
        var pgList = new[]
        {
            (tram1.MATRAM, "Phụ gia Sika ViscoCrete", 1),
            (tram1.MATRAM, "Phụ gia BASF MasterGlenium", 2),
            (tram2.MATRAM, "Phụ gia Mapei Dynamon", 1),
            (tram2.MATRAM, "Phụ gia Sika Plastiment", 2),
        };
        foreach (var (matram, ten, ma) in pgList)
        {
            context.McPhugias.Add(new McPhugia
            {
                TENPG = ten, MAPHUGIA = ma, MATRAM = matram
            });
        }
        await context.SaveChangesAsync();
        logger.LogInformation("Seeded 4 phụ gia");

        // ── Xe bồn (2 per trạm) ──
        var xeList = new[]
        {
            (tram1.MATRAM, "51C-123.45", "Nguyễn Văn A", 1),
            (tram1.MATRAM, "51C-678.90", "Trần Văn B", 2),
            (tram2.MATRAM, "61C-111.22", "Lê Văn C", 1),
            (tram2.MATRAM, "61C-333.44", "Phạm Văn D", 2),
        };
        foreach (var (matram, bienso, ten, ma) in xeList)
        {
            context.McXes.Add(new McXe
            {
                BIENSO = bienso, TENLAIXE = ten, MABX = ma,
                MATRAM = matram, MACHUTRAM = tenantId
            });
        }
        await context.SaveChangesAsync();
        logger.LogInformation("Seeded 4 xe bồn");

        // ── Mác bê tông (3 per trạm) + Soluongvl ──
        var cuavls1 = await context.McCuavls.Where(c => c.MATRAM == tram1.MATRAM)
            .OrderBy(c => c.STTCUAVL).ToListAsync();
        var cuavls2 = await context.McCuavls.Where(c => c.MATRAM == tram2.MATRAM)
            .OrderBy(c => c.STTCUAVL).ToListAsync();

        var macBTs = new[]
        {
            (tram1.MATRAM, "BT M200", 200, 25, "12±2", 850000.0, cuavls1,
                new[] { 450f, 0f, 350f, 0f, 280f, 0f, 185f, 3.5f, 0f }),
            (tram1.MATRAM, "BT M300", 300, 25, "12±2", 1050000.0, cuavls1,
                new[] { 400f, 0f, 400f, 0f, 360f, 0f, 175f, 5.0f, 0f }),
            (tram1.MATRAM, "BT M350", 350, 20, "14±2", 1200000.0, cuavls1,
                new[] { 380f, 0f, 420f, 0f, 400f, 0f, 170f, 6.0f, 0f }),
            (tram2.MATRAM, "BT M250", 250, 25, "12±2", 950000.0, cuavls2,
                new[] { 430f, 0f, 370f, 0f, 320f, 0f, 180f, 4.0f, 0f }),
            (tram2.MATRAM, "BT M300", 300, 25, "14±2", 1100000.0, cuavls2,
                new[] { 400f, 0f, 400f, 0f, 360f, 0f, 175f, 5.0f, 0f }),
            (tram2.MATRAM, "BT M400", 400, 20, "16±2", 1350000.0, cuavls2,
                new[] { 350f, 0f, 450f, 0f, 440f, 0f, 165f, 7.5f, 0f }),
        };

        var macBTEntities = new List<McMacbetong>();
        foreach (var (matram, ten, cuongdo, cotlieu, dosut, dongia, cuavls, quantities) in macBTs)
        {
            var mac = new McMacbetong
            {
                TENMACBETONG = ten, CUONGDO = cuongdo, COTLIEUMAX = cotlieu,
                DOSUT = dosut, DONGIA = dongia, MATRAM = matram,
                MAMACBT = macBTEntities.Count(m => m.MATRAM == matram) + 1
            };
            context.McMacbetongs.Add(mac);
            await context.SaveChangesAsync(); // need PK

            for (int i = 0; i < cuavls.Count && i < quantities.Length; i++)
            {
                if (quantities[i] > 0)
                {
                    context.McSoluongvls.Add(new McSoluongvl
                    {
                        MAMACBETONG = mac.MAMACBETONG,
                        MACUAVL = cuavls[i].MACUAVL,
                        SOLUONG = quantities[i],
                        TENCUAVL = cuavls[i].TENCUAVL
                    });
                }
            }
            macBTEntities.Add(mac);
        }
        await context.SaveChangesAsync();
        logger.LogInformation("Seeded 6 mác bê tông + định lượng vật liệu");

        // ── Đặt hàng (3 per trạm, liên kết KH + Dự án + Mác BT) ──
        var today = DateTime.Today;
        var dhList = new[]
        {
            // Trạm 1: KH[0] + DA[0] + MacBT[0]
            (tram1.MATRAM, khEntities[0].MAKH, daEntities[0].MADUAN, macBTEntities[0].MAMACBETONG,
                50f, today.AddDays(-5), 1, 10, 10f),
            // Trạm 1: KH[1] + DA[1] + MacBT[1]
            (tram1.MATRAM, khEntities[1].MAKH, daEntities[1].MADUAN, macBTEntities[1].MAMACBETONG,
                80f, today.AddDays(-3), 2, 5, 25f),
            // Trạm 1: KH[2] + DA[0] + MacBT[2]
            (tram1.MATRAM, khEntities[2].MAKH, daEntities[0].MADUAN, macBTEntities[2].MAMACBETONG,
                120f, today.AddDays(-1), 3, 8, 40f),
            // Trạm 2: KH[3] + DA[2] + MacBT[3]
            (tram2.MATRAM, khEntities[3].MAKH, daEntities[2].MADUAN, macBTEntities[3].MAMACBETONG,
                200f, today.AddDays(-4), 1, 15, 75f),
            // Trạm 2: KH[4] + DA[3] + MacBT[4]
            (tram2.MATRAM, khEntities[4].MAKH, daEntities[3].MADUAN, macBTEntities[4].MAMACBETONG,
                150f, today.AddDays(-2), 2, 12, 60f),
            // Trạm 2: KH[5] + DA[2] + MacBT[5]
            (tram2.MATRAM, khEntities[5].MAKH, daEntities[2].MADUAN, macBTEntities[5].MAMACBETONG,
                300f, today, 3, 20, 100f),
        };

        int dhCode = 1;
        foreach (var (matram, makh, maduan, mamac, m3, ngay, madh, sophieu, tichluy) in dhList)
        {
            context.McDathangs.Add(new McDathang
            {
                MADH = dhCode++,
                MAKH = makh, MADUAN = maduan, MAMACBETONG = mamac,
                METKHOIDATHANG = m3, NGAYDATHANG = ngay,
                TONGSOPHIEU = sophieu, METKHOITICHLUY = tichluy,
                HOATDONG = true, MATRAM = matram
            });
        }
        await context.SaveChangesAsync();
        logger.LogInformation("Seeded 6 đặt hàng");

        logger.LogInformation("Seeded 6 đặt hàng");

        // ── Phiếu xuất (MC_LSTRON + child tables) ──
        // Build tickets spanning the last 7 days across both stations
        // Each ticket: McLsdathang (order snapshot) → McLstron (ticket) → McLschitietmetron (batches) 
        //   + McLscuavl (gate snapshot log) → McLstronlscuavl (ticket-level gate totals)
        //   + McLschitietmetronlscuavl (batch-level gate quantities)

        var dathangs = await context.McDathangs.ToListAsync();
        var rng = new Random(42); // deterministic for reproducible seeds
        int malstronCounter = 1;

        // Gate snapshot log entries (McLscuavl) per station — mirrors McCuavl but in the log table
        var lscuavlMap = new Dictionary<int, List<McLscuavl>>(); // MATRAM → snapshot gates
        foreach (var tram in new[] { tram1, tram2 })
        {
            var masterGates = await context.McCuavls
                .Where(c => c.MATRAM == tram.MATRAM)
                .OrderBy(c => c.STTCUAVL).ToListAsync();
            var snapshots = new List<McLscuavl>();
            foreach (var mg in masterGates)
            {
                var snap = new McLscuavl
                {
                    MATRAM = tram.MATRAM,
                    MALOAIVL = mg.MALOAIVL,
                    TENCUAVL = mg.TENCUAVL
                };
                context.McLscuavls.Add(snap);
                snapshots.Add(snap);
            }
            await context.SaveChangesAsync(); // generate PKs
            lscuavlMap[tram.MATRAM] = snapshots;
        }
        logger.LogInformation("Seeded {Count} gate snapshot log entries", lscuavlMap.Values.Sum(l => l.Count));

        // Create LsDathang (order snapshots) for each DatHang
        var lsdathangMap = new Dictionary<int, McLsdathang>(); // MADH → McLsdathang
        foreach (var dh in dathangs)
        {
            // Find associated customer and project names
            var kh = khEntities.FirstOrDefault(k => k.MAKH == dh.MAKH);
            var da = daEntities.FirstOrDefault(d => d.MADUAN == dh.MADUAN);
            var lsdh = new McLsdathang
            {
                MADATHANG = dh.MADH ?? 0,
                METKHOIDATHANG = dh.METKHOIDATHANG,
                NGAYDATHANG = dh.NGAYDATHANG,
                TONGSOPHIEU = dh.TONGSOPHIEU,
                METKHOITICHLUY = dh.METKHOITICHLUY,
                TENKHACHHANG = kh?.TENKHACHHANG,
                TENDUAN = da?.TENDUAN,
                DIADIEMXD = da?.DIADIEMXD,
                TENHANGMUC = da?.TENHANGMUC,
                DIACHI = kh?.DIACHI
            };
            context.McLsdathangs.Add(lsdh);
            await context.SaveChangesAsync();
            lsdathangMap[dh.MADH ?? 0] = lsdh;
        }
        logger.LogInformation("Seeded {Count} order snapshots (MC_LSDATHANG)", lsdathangMap.Count);

        // Generate tickets across the last 7 days
        var ticketDefs = new List<(int matram, int dhIdx, int dayOffset, string bienso, string laixe, string macbt, int cuongdo, int cotlieu, string dosut, int batchCount, float m3PerBatch)>
        {
            // Trạm 1 — today
            (tram1.MATRAM, 0, 0, "51C-123.45", "Nguyễn Văn A", "BT M200", 200, 25, "12±2", 3, 7.5f),
            (tram1.MATRAM, 1, 0, "51C-678.90", "Trần Văn B", "BT M300", 300, 25, "12±2", 2, 8.0f),
            // Trạm 1 — yesterday
            (tram1.MATRAM, 0, -1, "51C-123.45", "Nguyễn Văn A", "BT M200", 200, 25, "12±2", 4, 7.0f),
            (tram1.MATRAM, 2, -1, "51C-678.90", "Trần Văn B", "BT M350", 350, 20, "14±2", 2, 9.0f),
            // Trạm 1 — 3 days ago
            (tram1.MATRAM, 1, -3, "51C-123.45", "Nguyễn Văn A", "BT M300", 300, 25, "12±2", 5, 6.5f),
            // Trạm 1 — 5 days ago
            (tram1.MATRAM, 0, -5, "51C-678.90", "Trần Văn B", "BT M200", 200, 25, "12±2", 3, 8.0f),
            // Trạm 2 — today
            (tram2.MATRAM, 3, 0, "61C-111.22", "Lê Văn C", "BT M250", 250, 25, "12±2", 4, 7.0f),
            (tram2.MATRAM, 4, 0, "61C-333.44", "Phạm Văn D", "BT M300", 300, 25, "14±2", 3, 8.5f),
            // Trạm 2 — yesterday
            (tram2.MATRAM, 3, -1, "61C-111.22", "Lê Văn C", "BT M250", 250, 25, "12±2", 2, 7.5f),
            (tram2.MATRAM, 5, -1, "61C-333.44", "Phạm Văn D", "BT M400", 400, 20, "16±2", 3, 6.0f),
            // Trạm 2 — 2 days ago
            (tram2.MATRAM, 4, -2, "61C-111.22", "Lê Văn C", "BT M300", 300, 25, "14±2", 4, 7.0f),
            // Trạm 2 — 4 days ago
            (tram2.MATRAM, 3, -4, "61C-333.44", "Phạm Văn D", "BT M250", 250, 25, "12±2", 5, 6.5f),
        };

        int totalTickets = 0;
        int totalBatches = 0;
        int sophieuCounter = 1;

        foreach (var td in ticketDefs)
        {
            var ngaytron = today.AddDays(td.dayOffset);
            var startHour = 6 + rng.Next(0, 3); // 6-8 AM start
            var dh = dathangs[td.dhIdx];
            var lsdh = lsdathangMap[dh.MADH ?? 0];
            var gates = lscuavlMap[td.matram];

            var ticket = new McLstron
            {
                MALSTRON = malstronCounter++,
                MATRAM = td.matram,
                BIENSO = td.bienso,
                STTLSDATHANG = lsdh.STT,
                SOPHIEU = sophieuCounter++,
                NGAYTRON = ngaytron,
                GIOBATDAU = ngaytron.AddHours(startHour).AddMinutes(rng.Next(0, 30)),
                GIOXONG = ngaytron.AddHours(startHour + 1).AddMinutes(rng.Next(30, 59)),
                TENMACBETONG = td.macbt,
                CUONGDO = td.cuongdo,
                COTLIEUMAX = td.cotlieu,
                DOSUT = td.dosut,
                TENLAIXE = td.laixe,
                CUONGDOMAC = td.cuongdo,
                COTLIEUMAXMAC = td.cotlieu,
                DOSUTMAXMAC = td.dosut,
                USERNAME = "admin",
                SOPHIEUTHANG = sophieuCounter - 1
            };
            context.McLstrons.Add(ticket);
            await context.SaveChangesAsync(); // get PK

            // Ticket-level gate totals (McLstronlscuavl)
            // Base quantities per gate type (realistic for concrete batching)
            var baseQty = new float[] { 450, 0, 350, 0, 280, 0, 185, 3.5f, 0 };
            for (int g = 0; g < gates.Count && g < baseQty.Length; g++)
            {
                if (baseQty[g] > 0)
                {
                    var total = baseQty[g] * td.batchCount * (0.9f + (float)rng.NextDouble() * 0.2f);
                    context.McLstronlscuavls.Add(new McLstronlscuavl
                    {
                        STTLSTRON = ticket.STTLSTRON,
                        MACUAVL = gates[g].MACUAVL,
                        SOLUONGTHUCTE = (float)Math.Round(total, 1),
                        SOLUONGDM = (float)Math.Round(total * 1.02, 1) // design mix slightly higher
                    });
                }
            }

            // Batches (McLschitietmetron + McLschitietmetronlscuavl)
            for (int b = 0; b < td.batchCount; b++)
            {
                var batch = new McLschitietmetron
                {
                    STTLSTRON = ticket.STTLSTRON,
                    M3METRON = td.m3PerBatch * (0.95f + (float)rng.NextDouble() * 0.1f),
                    SOTTMETRON = b + 1
                };
                context.McLschitietmetrons.Add(batch);
                await context.SaveChangesAsync(); // get PK

                // Per-batch gate quantities
                for (int g = 0; g < gates.Count && g < baseQty.Length; g++)
                {
                    if (baseQty[g] > 0)
                    {
                        var qty = baseQty[g] * (0.9f + (float)rng.NextDouble() * 0.2f);
                        context.McLschitietmetronlscuavls.Add(new McLschitietmetronlscuavl
                        {
                            MACHITIETMETRON = batch.MACHITIETMETRON,
                            MACUAVL = gates[g].MACUAVL,
                            SOLUONG = (float)Math.Round(qty, 1),
                            SOLUONGT = (float)Math.Round(qty * 0.98, 1),
                            SOLUONGCP = (float)Math.Round(qty * 1.02, 1)
                        });
                    }
                }
                totalBatches++;
            }
            await context.SaveChangesAsync();
            totalTickets++;
        }

        logger.LogInformation("Seeded {Tickets} phiếu xuất with {Batches} mẻ trộn across 7 days", totalTickets, totalBatches);
        logger.LogInformation("Demo business data seeded: 2 trạm, 18 cửa VL, 6 KH, 4 DA, 4 PG, 4 xe, 6 mác BT, 6 đặt hàng, {Tickets} phiếu xuất", totalTickets);
    }
}
