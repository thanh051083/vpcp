using VPCP.Core.Entities;
using VPCP.Core.Entities.Legacy;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace VPCP.Infrastructure.Data;

public class AppDbContext : IdentityDbContext<AppUser, AppRole, int>
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Tenant> Tenants => Set<Tenant>();
    public DbSet<AppGroup> Groups => Set<AppGroup>();
    public DbSet<AppUserGroup> UserGroups => Set<AppUserGroup>();
    public DbSet<AppGroupRole> GroupRoles => Set<AppGroupRole>();
    public DbSet<Permission> Permissions => Set<Permission>();
    public DbSet<AppRolePermission> RolePermissions => Set<AppRolePermission>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<ErrorLog> ErrorLogs => Set<ErrorLog>();
    public DbSet<SystemSetting> SystemSettings => Set<SystemSetting>();
    public DbSet<TenantPermission> TenantPermissions => Set<TenantPermission>();

    // Legacy trạm trộn entities
    public DbSet<McTramtron> McTramtrons => Set<McTramtron>();
    public DbSet<McCuavl> McCuavls => Set<McCuavl>();
    public DbSet<McDathang> McDathangs => Set<McDathang>();
    public DbSet<McDuan> McDuans => Set<McDuan>();
    public DbSet<McXe> McXes => Set<McXe>();
    public DbSet<McKhachhang> McKhachhangs => Set<McKhachhang>();
    public DbSet<McLoaivl> McLoaivls => Set<McLoaivl>();
    public DbSet<McMacbetong> McMacbetongs => Set<McMacbetong>();
    public DbSet<McPhugia> McPhugias => Set<McPhugia>();
    public DbSet<McLstron> McLstrons => Set<McLstron>();
    public DbSet<McLschitietmetron> McLschitietmetrons => Set<McLschitietmetron>();
    public DbSet<McLscuavl> McLscuavls => Set<McLscuavl>();
    public DbSet<McLsdathang> McLsdathangs => Set<McLsdathang>();
    public DbSet<McLsloaivl> McLsloaivls => Set<McLsloaivl>();
    public DbSet<McLsthietbi> McLsthietbis => Set<McLsthietbi>();
    public DbSet<McLsvatlieu> McLsvatlieus => Set<McLsvatlieu>();
    public DbSet<McDathangtramtron> McDathangtramtrons => Set<McDathangtramtron>();
    public DbSet<McSoluongvl> McSoluongvls => Set<McSoluongvl>();
    public DbSet<McLstronlscuavl> McLstronlscuavls => Set<McLstronlscuavl>();
    public DbSet<McLschitietmetronlscuavl> McLschitietmetronlscuavls => Set<McLschitietmetronlscuavl>();
    public DbSet<McThongtinthietbi> McThongtinthietbis => Set<McThongtinthietbi>();

    // Phase 6: custom DOCX template entities
    public DbSet<TenantTemplate> TenantTemplates => Set<TenantTemplate>();
    public DbSet<TenantButtonMapping> TenantButtonMappings => Set<TenantButtonMapping>();
    public DbSet<DocxPlaceholder> DocxPlaceholders => Set<DocxPlaceholder>();

    // Phase 7: menu configuration
    public DbSet<MenuItemConfig> MenuItemConfigs => Set<MenuItemConfig>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        // Rename Identity tables
        builder.Entity<AppUser>(b => b.ToTable("AppUsers"));
        builder.Entity<AppRole>(b => b.ToTable("AppRoles"));
        builder.Entity<Microsoft.AspNetCore.Identity.IdentityUserRole<int>>(b => b.ToTable("AppUserRoles"));
        builder.Entity<Microsoft.AspNetCore.Identity.IdentityUserClaim<int>>(b => b.ToTable("AppUserClaims"));
        builder.Entity<Microsoft.AspNetCore.Identity.IdentityUserLogin<int>>(b => b.ToTable("AppUserLogins"));
        builder.Entity<Microsoft.AspNetCore.Identity.IdentityRoleClaim<int>>(b => b.ToTable("AppRoleClaims"));
        builder.Entity<Microsoft.AspNetCore.Identity.IdentityUserToken<int>>(b => b.ToTable("AppUserTokens"));

        // Tenant
        builder.Entity<Tenant>(b =>
        {
            b.HasIndex(t => t.Code).IsUnique();
            b.Property(t => t.Name).HasMaxLength(200).IsRequired();
            b.Property(t => t.Code).HasMaxLength(50).IsRequired();
            b.HasQueryFilter(t => !t.IsDeleted);
        });

        // AppUser
        builder.Entity<AppUser>(b =>
        {
            b.Property(u => u.FullName).HasMaxLength(200).IsRequired();
            b.HasOne(u => u.Tenant)
                .WithMany(t => t.Users)
                .HasForeignKey(u => u.TenantId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // AppRole
        builder.Entity<AppRole>(b =>
        {
            b.HasOne(r => r.Tenant)
                .WithMany(t => t.Roles)
                .HasForeignKey(r => r.TenantId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // AppGroup
        builder.Entity<AppGroup>(b =>
        {
            b.Property(g => g.Name).HasMaxLength(200).IsRequired();
            b.HasOne(g => g.Tenant)
                .WithMany(t => t.Groups)
                .HasForeignKey(g => g.TenantId)
                .OnDelete(DeleteBehavior.Restrict);
            b.HasQueryFilter(g => !g.IsDeleted);
        });

        // UserGroup (many-to-many) — match AppGroup query filter
        builder.Entity<AppUserGroup>(b =>
        {
            b.HasKey(ug => new { ug.UserId, ug.GroupId });
            b.HasOne(ug => ug.User)
                .WithMany(u => u.UserGroups)
                .HasForeignKey(ug => ug.UserId)
                .OnDelete(DeleteBehavior.Cascade);
            b.HasOne(ug => ug.Group)
                .WithMany(g => g.UserGroups)
                .HasForeignKey(ug => ug.GroupId)
                .OnDelete(DeleteBehavior.Cascade);
            b.HasQueryFilter(ug => !ug.Group.IsDeleted);
        });

        // GroupRole (many-to-many) — match AppGroup query filter
        builder.Entity<AppGroupRole>(b =>
        {
            b.HasKey(gr => new { gr.GroupId, gr.RoleId });
            b.HasOne(gr => gr.Group)
                .WithMany(g => g.GroupRoles)
                .HasForeignKey(gr => gr.GroupId)
                .OnDelete(DeleteBehavior.Cascade);
            b.HasOne(gr => gr.Role)
                .WithMany()
                .HasForeignKey(gr => gr.RoleId)
                .OnDelete(DeleteBehavior.Cascade);
            b.HasQueryFilter(gr => !gr.Group.IsDeleted);
        });

        // Permission
        builder.Entity<Permission>(b =>
        {
            b.HasIndex(p => p.Code).IsUnique();
            b.Property(p => p.Code).HasMaxLength(100).IsRequired();
            b.Property(p => p.Name).HasMaxLength(200).IsRequired();
            b.Property(p => p.Module).HasMaxLength(100).IsRequired();
            b.HasQueryFilter(p => !p.IsDeleted);
        });

        // RolePermission (many-to-many) — match Permission query filter
        builder.Entity<AppRolePermission>(b =>
        {
            b.HasKey(rp => new { rp.RoleId, rp.PermissionId });
            b.HasOne(rp => rp.Role)
                .WithMany(r => r.RolePermissions)
                .HasForeignKey(rp => rp.RoleId)
                .OnDelete(DeleteBehavior.Cascade);
            b.HasOne(rp => rp.Permission)
                .WithMany(p => p.RolePermissions)
                .HasForeignKey(rp => rp.PermissionId)
                .OnDelete(DeleteBehavior.Cascade);
            b.HasQueryFilter(rp => !rp.Permission.IsDeleted);
        });

        // AuditLog
        builder.Entity<AuditLog>(b =>
        {
            b.HasIndex(a => a.Timestamp);
            b.HasIndex(a => a.TenantId);
            b.HasIndex(a => a.UserId);
            b.Property(a => a.Action).HasMaxLength(100).IsRequired();
        });

        // ErrorLog
        builder.Entity<ErrorLog>(b =>
        {
            b.HasIndex(e => e.Timestamp);
            b.HasIndex(e => e.Level);
            b.HasIndex(e => e.StatusCode);
            b.Property(e => e.Level).HasMaxLength(20).IsRequired();
            b.Property(e => e.Message).IsRequired();
            b.Property(e => e.ExceptionType).HasMaxLength(500);
            b.Property(e => e.Source).HasMaxLength(500);
            b.Property(e => e.RequestPath).HasMaxLength(2000);
            b.Property(e => e.RequestMethod).HasMaxLength(10);
        });

        // SystemSetting
        builder.Entity<SystemSetting>(b =>
        {
            b.HasKey(s => s.Key);
            b.Property(s => s.Key).HasMaxLength(100);
            b.Property(s => s.Value).HasMaxLength(2000);
        });

        // TenantPermission — which permissions a tenant can use
        builder.Entity<TenantPermission>(b =>
        {
            b.HasKey(tp => new { tp.TenantId, tp.PermissionId });
            b.HasOne(tp => tp.Tenant)
                .WithMany(t => t.TenantPermissions)
                .HasForeignKey(tp => tp.TenantId)
                .OnDelete(DeleteBehavior.Cascade);
            b.HasOne(tp => tp.Permission)
                .WithMany()
                .HasForeignKey(tp => tp.PermissionId)
                .OnDelete(DeleteBehavior.Cascade);
            b.HasQueryFilter(tp => !tp.Permission.IsDeleted);
        });

        // ============================================================
        // Legacy trạm trộn tables (MC_ prefix)
        // ============================================================

        // MC_TRAMTRON
        builder.Entity<McTramtron>(b =>
        {
            b.ToTable("MC_TRAMTRON");
            b.HasKey(x => x.MATRAM);
            b.Property(x => x.SDT).HasMaxLength(50);
            b.Property(x => x.IPMAYTRAM).HasMaxLength(20);
            b.HasOne(x => x.Tenant)
                .WithMany(t => t.TramtronList)
                .HasForeignKey(x => x.MACHUTRAM)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // MC_CUAVL
        builder.Entity<McCuavl>(b =>
        {
            b.ToTable("MC_CUAVL");
            b.HasKey(x => x.MACUAVL);
            b.Property(x => x.DONVITINH).HasMaxLength(50);
            b.HasOne(x => x.Tramtron)
                .WithMany(t => t.CuavlList)
                .HasForeignKey(x => x.MATRAM)
                .OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.Loaivl)
                .WithMany(l => l.CuavlList)
                .HasForeignKey(x => x.MALOAIVL)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // MC_DATHANG
        builder.Entity<McDathang>(b =>
        {
            b.ToTable("MC_DATHANG");
            b.HasKey(x => x.MADATHANG);
            b.HasOne(x => x.Khachhang)
                .WithMany(k => k.DathangList)
                .HasForeignKey(x => x.MAKH)
                .OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.Duan)
                .WithMany(d => d.DathangList)
                .HasForeignKey(x => x.MADUAN)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // MC_DUAN
        builder.Entity<McDuan>(b =>
        {
            b.ToTable("MC_DUAN");
            b.HasKey(x => x.MADUAN);
        });

        // MC_XE
        builder.Entity<McXe>(b =>
        {
            b.ToTable("MC_XE");
            b.HasKey(x => x.MAXE);
            b.HasOne(x => x.Tramtron)
                .WithMany(t => t.XeList)
                .HasForeignKey(x => x.MATRAM)
                .OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.Tenant)
                .WithMany(t => t.XeList)
                .HasForeignKey(x => x.MACHUTRAM)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // MC_KHACHHANG
        builder.Entity<McKhachhang>(b =>
        {
            b.ToTable("MC_KHACHHANG");
            b.HasKey(x => x.MAKH);
            b.HasOne(x => x.Tenant)
                .WithMany(t => t.KhachhangList)
                .HasForeignKey(x => x.MACHUTRAM)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // MC_LOAIVL
        builder.Entity<McLoaivl>(b =>
        {
            b.ToTable("MC_LOAIVL");
            b.HasKey(x => x.MALOAIVL);
        });

        // MC_MACBETONG
        builder.Entity<McMacbetong>(b =>
        {
            b.ToTable("MC_MACBETONG");
            b.HasKey(x => x.MAMACBETONG);
            b.HasOne(x => x.Tramtron)
                .WithMany(t => t.MacbetongList)
                .HasForeignKey(x => x.MATRAM)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // MC_PHUGIA
        builder.Entity<McPhugia>(b =>
        {
            b.ToTable("MC_PHUGIA");
            b.HasKey(x => x.MAPG);
            b.Property(x => x.TENPG).HasMaxLength(50);
        });

        // MC_LSTRON
        builder.Entity<McLstron>(b =>
        {
            b.ToTable("MC_LSTRON");
            b.HasKey(x => x.STTLSTRON);
            b.HasOne(x => x.Lsdathang)
                .WithMany(d => d.LstronList)
                .HasForeignKey(x => x.STTLSDATHANG)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // MC_LSCHITIETMETRON
        builder.Entity<McLschitietmetron>(b =>
        {
            b.ToTable("MC_LSCHITIETMETRON");
            b.HasKey(x => x.MACHITIETMETRON);
            b.HasOne(x => x.Lstron)
                .WithMany(l => l.LschitietmetronList)
                .HasForeignKey(x => x.STTLSTRON)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // MC_LSCUAVL
        builder.Entity<McLscuavl>(b =>
        {
            b.ToTable("MC_LSCUAVL");
            b.HasKey(x => x.MACUAVL);
            b.HasOne(x => x.Lsloaivl)
                .WithMany(l => l.LscuavlList)
                .HasForeignKey(x => x.MALOAIVL)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // MC_LSDATHANG
        builder.Entity<McLsdathang>(b =>
        {
            b.ToTable("MC_LSDATHANG");
            b.HasKey(x => x.STT);
        });

        // MC_LSLOAIVL
        builder.Entity<McLsloaivl>(b =>
        {
            b.ToTable("MC_LSLOAIVL");
            b.HasKey(x => x.MALOAIVL);
        });

        // MC_LSTHIETBI
        builder.Entity<McLsthietbi>(b =>
        {
            b.ToTable("MC_LSTHIETBI");
            b.HasKey(x => x.STT);
            b.Property(x => x.TENTHIETBI).HasMaxLength(50);
            b.Property(x => x.NHANVIENBAOTRI).HasMaxLength(50);
            b.Property(x => x.NHANVIENVANHANH).HasMaxLength(50);
        });

        // MC_LSVATLIEU
        builder.Entity<McLsvatlieu>(b =>
        {
            b.ToTable("MC_LSVATLIEU");
            b.HasKey(x => x.STT);
            b.Property(x => x.DONVI).HasMaxLength(50);
            b.Property(x => x.TENVL).HasMaxLength(50);
            b.Property(x => x.LOAIVL).HasMaxLength(50);
        });

        // MC_DATHANGTRAMTRON — composite PK (MATRAM, MADATHANG)
        builder.Entity<McDathangtramtron>(b =>
        {
            b.ToTable("MC_DATHANGTRAMTRON");
            b.HasKey(x => new { x.MATRAM, x.MADATHANG });
            b.HasOne(x => x.Tramtron)
                .WithMany(t => t.DathangtramtronList)
                .HasForeignKey(x => x.MATRAM)
                .OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.Dathang)
                .WithMany(d => d.DathangtramtronList)
                .HasForeignKey(x => x.MADATHANG)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // MC_SOLUONGVL — composite PK (MAMACBETONG, MACUAVL)
        builder.Entity<McSoluongvl>(b =>
        {
            b.ToTable("MC_SOLUONGVL");
            b.HasKey(x => new { x.MAMACBETONG, x.MACUAVL });
            b.HasOne(x => x.Macbetong)
                .WithMany(m => m.SoluongvlList)
                .HasForeignKey(x => x.MAMACBETONG)
                .OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.Cuavl)
                .WithMany(c => c.SoluongvlList)
                .HasForeignKey(x => x.MACUAVL)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // MC_LSTRONLSCUAVL — composite PK (STTLSTRON, MACUAVL)
        builder.Entity<McLstronlscuavl>(b =>
        {
            b.ToTable("MC_LSTRONLSCUAVL");
            b.HasKey(x => new { x.STTLSTRON, x.MACUAVL });
            b.HasOne(x => x.Lstron)
                .WithMany(l => l.LstronlscuavlList)
                .HasForeignKey(x => x.STTLSTRON)
                .OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.Lscuavl)
                .WithMany(c => c.LstronlscuavlList)
                .HasForeignKey(x => x.MACUAVL)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // MC_LSCHITIETMETRONLSCUAVL — composite PK (MACHITIETMETRON, MACUAVL)
        builder.Entity<McLschitietmetronlscuavl>(b =>
        {
            b.ToTable("MC_LSCHITIETMETRONLSCUAVL");
            b.HasKey(x => new { x.MACHITIETMETRON, x.MACUAVL });
            b.HasOne(x => x.Lschitietmetron)
                .WithMany(l => l.LschitietmetronlscuavlList)
                .HasForeignKey(x => x.MACHITIETMETRON)
                .OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.Lscuavl)
                .WithMany(c => c.LschitietmetronlscuavlList)
                .HasForeignKey(x => x.MACUAVL)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // MC_THONGTINTHIETBI — STT is NOT identity
        builder.Entity<McThongtinthietbi>(b =>
        {
            b.ToTable("MC_THONGTINTHIETBI");
            b.HasKey(x => x.STT);
            b.Property(x => x.STT).ValueGeneratedNever();
            b.Property(x => x.TENTHIETBI).HasMaxLength(50);
        });

        // ============================================================
        // Phase 6: Custom DOCX Template entities
        // ============================================================

        builder.Entity<TenantTemplate>(b =>
        {
            b.HasIndex(t => t.TenantId);
            b.Property(t => t.FileName).HasMaxLength(500).IsRequired();
            b.Property(t => t.DisplayName).HasMaxLength(200).IsRequired();
            b.Property(t => t.StoredName).HasMaxLength(200).IsRequired();
            b.HasQueryFilter(t => !t.IsDeleted);
        });

        builder.Entity<TenantButtonMapping>(b =>
        {
            b.HasKey(m => new { m.TenantId, m.ButtonIndex });
            b.HasOne<TenantTemplate>()
                .WithMany()
                .HasForeignKey(m => m.TenantTemplateId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<DocxPlaceholder>(b =>
        {
            b.HasIndex(d => d.FieldName).IsUnique();
            b.Property(d => d.FieldName).HasMaxLength(100).IsRequired();
            b.Property(d => d.Description).HasMaxLength(500).IsRequired();
            b.Property(d => d.DataSource).HasMaxLength(200).IsRequired();
            b.Property(d => d.FormatHint).HasMaxLength(50);
        });

        // Phase 7: MenuItemConfig
        builder.Entity<MenuItemConfig>(b =>
        {
            b.HasIndex(m => m.MenuKey).IsUnique();
            b.Property(m => m.MenuKey).HasMaxLength(100).IsRequired();
            b.Property(m => m.ParentMenuKey).HasMaxLength(100);
            b.HasQueryFilter(m => !m.IsDeleted);
        });
    }
}
