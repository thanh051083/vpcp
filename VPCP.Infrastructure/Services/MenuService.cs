using VPCP.Core.Entities;
using VPCP.Core.Interfaces;
using VPCP.Core.Models;
using VPCP.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace VPCP.Infrastructure.Services;

public class MenuService : IMenuService
{
    private readonly AppDbContext _context;
    private readonly IMemoryCache _cache;
    private const string CacheKey = "MenuConfig_Global";

    public MenuService(AppDbContext context, IMemoryCache cache)
    {
        _context = context;
        _cache = cache;
    }

    public async Task<IList<MenuItemViewModel>> GetOrderedItemsAsync()
    {
        if (_cache.TryGetValue(CacheKey, out IList<MenuItemViewModel>? cached) && cached != null)
            return cached;

        var dbItems = await _context.MenuItemConfigs
            .AsNoTracking()
            .Where(m => !m.IsHidden)
            .OrderBy(m => m.Order)
            .ToListAsync();

        IList<MenuItemViewModel> result;
        if (!dbItems.Any())
            result = GetDefaultMenuItems();
        else
            result = dbItems.Select(MapFromDb).ToList();

        _cache.Set(CacheKey, result);  // no expiry — indefinite per D-12
        return result;
    }

    public async Task<IList<MenuItemViewModel>> GetAllItemsForAdminAsync()
    {
        var dbItems = await _context.MenuItemConfigs
            .AsNoTracking()
            .IgnoreQueryFilters()
            .Where(m => !m.IsDeleted)
            .OrderBy(m => m.Order)
            .ToListAsync();

        if (!dbItems.Any())
            return GetDefaultMenuItems();

        return dbItems.Select(MapFromDb).ToList();
    }

    public async Task EnsureDefaultsSeededAsync(string user)
    {
        var hasAny = await _context.MenuItemConfigs
            .IgnoreQueryFilters()
            .AnyAsync(m => !m.IsDeleted);

        if (hasAny) return;

        var now = DateTime.UtcNow;
        // Fetch all existing rows (including soft-deleted) to avoid unique-key violations
        var existing = await _context.MenuItemConfigs
            .IgnoreQueryFilters()
            .ToDictionaryAsync(m => m.MenuKey);

        foreach (var def in GetDefaultMenuItems())
        {
            if (existing.TryGetValue(def.MenuKey, out var row))
            {
                row.IsDeleted     = false;
                row.ParentMenuKey = def.ParentMenuKey;
                row.Order         = def.Order;
                row.IsHidden      = false;
                row.UpdatedAt     = now;
                row.UpdatedBy     = user;
            }
            else
            {
                _context.MenuItemConfigs.Add(new MenuItemConfig
                {
                    MenuKey       = def.MenuKey,
                    ParentMenuKey = def.ParentMenuKey,
                    Order         = def.Order,
                    IsHidden      = false,
                    IsGroup       = def.IsGroup,
                    Icon          = def.Icon,
                    CreatedAt     = now,
                    CreatedBy     = user,
                });
            }
        }
        await _context.SaveChangesAsync();
        InvalidateCache();
    }

    public void InvalidateCache() => _cache.Remove(CacheKey);

    public IList<MenuItemViewModel> GetDefaultItems() => GetDefaultMenuItems();

    // Static metadata dictionary keyed by MenuKey.
    // UI display data (Icon, LocalizedNameKey, Route, IsGroup) never changes — only
    // Order, IsHidden, and ParentMenuKey are stored in DB. Metadata stays in code.
    private static readonly Dictionary<string, MenuItemViewModel> _metadata =
        GetDefaultMenuItems().ToDictionary(m => m.MenuKey);

    private static MenuItemViewModel MapFromDb(MenuItemConfig m)
    {
        bool isKnown = _metadata.TryGetValue(m.MenuKey, out var meta);
        meta ??= new MenuItemViewModel { MenuKey = m.MenuKey };
        return new MenuItemViewModel
        {
            MenuKey             = m.MenuKey,
            ParentMenuKey       = m.ParentMenuKey,
            Order               = m.Order,
            IsHidden            = m.IsHidden,
            Icon                = isKnown ? meta.Icon : (m.Icon ?? ""),
            LocalizedNameKey    = isKnown ? meta.LocalizedNameKey : "",
            DisplayName         = string.IsNullOrEmpty(m.DisplayName) ? null : m.DisplayName,
            Route               = isKnown ? meta.Route : null,
            IsGroup             = isKnown ? meta.IsGroup : m.IsGroup,
            RequiredPermissions = meta.RequiredPermissions,
            ShowForSuperAdmin   = meta.ShowForSuperAdmin,
        };
    }

    private static IList<MenuItemViewModel> GetDefaultMenuItems() => new List<MenuItemViewModel>
    {
        // 1. Trang chu nghiep vu — MenuKey must match PermissionCodes.DashboardBusinessView
        new() { MenuKey="DashboardBusiness.View",  ParentMenuKey=null, Order=1,  IsHidden=false, Icon="ti-home",           LocalizedNameKey="Nav_TrangChu",         Route="/Dashboard",        IsGroup=false, RequiredPermissions=Array.Empty<string>(), ShowForSuperAdmin=false },
        // 2. Danh muc (group)
        new() { MenuKey="DanhMuc.View",             ParentMenuKey=null, Order=2,  IsHidden=false, Icon="ti-database",       LocalizedNameKey="Nav_DanhMuc",          Route=null,                IsGroup=true,  RequiredPermissions=Array.Empty<string>(), ShowForSuperAdmin=false },
        // 3-6. Danh muc children
        new() { MenuKey="KhachHang.View",           ParentMenuKey="DanhMuc.View", Order=3,  IsHidden=false, Icon="", LocalizedNameKey="Nav_KhachHang",        Route="/KhachHang",        IsGroup=false, RequiredPermissions=Array.Empty<string>(), ShowForSuperAdmin=false },
        new() { MenuKey="DuAn.View",                ParentMenuKey="DanhMuc.View", Order=4,  IsHidden=false, Icon="", LocalizedNameKey="Nav_DuAn",             Route="/DuAn",             IsGroup=false, RequiredPermissions=Array.Empty<string>(), ShowForSuperAdmin=false },
        new() { MenuKey="Xe.View",                  ParentMenuKey="DanhMuc.View", Order=5,  IsHidden=false, Icon="", LocalizedNameKey="Nav_Xe",               Route="/Xe",               IsGroup=false, RequiredPermissions=Array.Empty<string>(), ShowForSuperAdmin=false },
        new() { MenuKey="PhuGia.View",              ParentMenuKey="DanhMuc.View", Order=6,  IsHidden=false, Icon="", LocalizedNameKey="Nav_PhuGia",           Route="/PhuGia",           IsGroup=false, RequiredPermissions=Array.Empty<string>(), ShowForSuperAdmin=false },
        // 7. Cap phoi
        new() { MenuKey="MacBeTong.View",           ParentMenuKey=null, Order=7,  IsHidden=false, Icon="ti-flask",          LocalizedNameKey="Nav_CapPhoi",          Route="/MacBeTong",        IsGroup=false, RequiredPermissions=Array.Empty<string>(), ShowForSuperAdmin=false },
        // 8. Dat hang
        new() { MenuKey="DatHang.View",             ParentMenuKey=null, Order=8,  IsHidden=false, Icon="ti-clipboard-list", LocalizedNameKey="Nav_DatHang",          Route="/DatHang",          IsGroup=false, RequiredPermissions=Array.Empty<string>(), ShowForSuperAdmin=false },
        // 9. Phieu xuat
        new() { MenuKey="PhieuXuat.View",           ParentMenuKey=null, Order=9,  IsHidden=false, Icon="ti-file-text",      LocalizedNameKey="Nav_PhieuXuat",        Route="/PhieuXuat",        IsGroup=false, RequiredPermissions=Array.Empty<string>(), ShowForSuperAdmin=false },
        // 10. Thong ke
        new() { MenuKey="ThongKe.View",             ParentMenuKey=null, Order=10, IsHidden=false, Icon="ti-chart-bar",      LocalizedNameKey="Nav_ThongKe",          Route="/ThongKe",          IsGroup=false, RequiredPermissions=Array.Empty<string>(), ShowForSuperAdmin=false },
        // 11. Cai dat (group)
        new() { MenuKey="CaiDat.View",              ParentMenuKey=null, Order=11, IsHidden=false, Icon="ti-settings",       LocalizedNameKey="Nav_CaiDat",           Route=null,                IsGroup=true,  RequiredPermissions=Array.Empty<string>(), ShowForSuperAdmin=false },
        // 12-14. Cai dat children
        new() { MenuKey="TramTron.View",            ParentMenuKey="CaiDat.View",  Order=12, IsHidden=false, Icon="", LocalizedNameKey="Nav_TramTron",         Route="/TramTron",         IsGroup=false, RequiredPermissions=Array.Empty<string>(), ShowForSuperAdmin=false },
        new() { MenuKey="CuaVatLieu.View",          ParentMenuKey="CaiDat.View",  Order=13, IsHidden=false, Icon="", LocalizedNameKey="Nav_CuaVatLieu",       Route="/CuaVatLieu",       IsGroup=false, RequiredPermissions=Array.Empty<string>(), ShowForSuperAdmin=false },
        new() { MenuKey="KieuDongBo.View",          ParentMenuKey="CaiDat.View",  Order=14, IsHidden=false, Icon="", LocalizedNameKey="Nav_KieuDongBo",       Route="/KieuDongBo",       IsGroup=false, RequiredPermissions=Array.Empty<string>(), ShowForSuperAdmin=false },
        // 16. He thong (multi-perm group)
        new() { MenuKey="System.NavGroup",          ParentMenuKey=null, Order=16, IsHidden=false, Icon="ti-tool",           LocalizedNameKey="Nav_HeThong",          Route=null,                IsGroup=true,  RequiredPermissions=new[]{"Users.View","Groups.View","Roles.View"}, ShowForSuperAdmin=false },
        // 17-19. He thong children
        new() { MenuKey="Users.View",               ParentMenuKey="System.NavGroup", Order=17, IsHidden=false, Icon="", LocalizedNameKey="Nav_NguoiDung",       Route="/Users",            IsGroup=false, RequiredPermissions=Array.Empty<string>(), ShowForSuperAdmin=false },
        new() { MenuKey="Groups.View",              ParentMenuKey="System.NavGroup", Order=18, IsHidden=false, Icon="", LocalizedNameKey="Nav_Nhom",            Route="/Groups",           IsGroup=false, RequiredPermissions=Array.Empty<string>(), ShowForSuperAdmin=false },
        new() { MenuKey="Roles.View",               ParentMenuKey="System.NavGroup", Order=19, IsHidden=false, Icon="", LocalizedNameKey="Nav_VaiTro",          Route="/Roles",            IsGroup=false, RequiredPermissions=Array.Empty<string>(), ShowForSuperAdmin=false },
        // 20. Quan ly Menu (SuperAdmin only — MenuAdmin.View is SystemOnly)
        new() { MenuKey="MenuAdmin.View",           ParentMenuKey="System.NavGroup", Order=20, IsHidden=false, Icon="ti-menu-2",         LocalizedNameKey="Nav_QuanLyMenu",       Route="/MenuAdmin",        IsGroup=false, RequiredPermissions=Array.Empty<string>(), ShowForSuperAdmin=false },
        // 21. Khach hang VPCP (Tenants)
        new() { MenuKey="Tenants.View",             ParentMenuKey=null, Order=21, IsHidden=false, Icon="ti-building",       LocalizedNameKey="Nav_KhachHangVPCP",     Route="/Tenants",          IsGroup=false, RequiredPermissions=Array.Empty<string>(), ShowForSuperAdmin=false },
        // 22. Nhat ky hoat dong
        new() { MenuKey="Audit.View",               ParentMenuKey=null, Order=22, IsHidden=false, Icon="ti-list-details",   LocalizedNameKey="Nav_NhatKyHoatDong",  Route="/Audit",            IsGroup=false, RequiredPermissions=Array.Empty<string>(), ShowForSuperAdmin=false },
        // 23. Nhat ky loi
        new() { MenuKey="ErrorLogs.View",           ParentMenuKey=null, Order=23, IsHidden=false, Icon="ti-bug",            LocalizedNameKey="Nav_NhatKyLoi",        Route="/ErrorLogs",        IsGroup=false, RequiredPermissions=Array.Empty<string>(), ShowForSuperAdmin=false },
        // 24. Thiet lap chung
        new() { MenuKey="Settings.View",            ParentMenuKey=null, Order=24, IsHidden=false, Icon="ti-adjustments",    LocalizedNameKey="Nav_ThietLapChung",    Route="/Settings",         IsGroup=false, RequiredPermissions=Array.Empty<string>(), ShowForSuperAdmin=false },
        // 25. Quan ly template
        new() { MenuKey="Templates.View",           ParentMenuKey=null, Order=25, IsHidden=false, Icon="ti-file-text",      LocalizedNameKey="Nav_QuanLyTemplate",   Route="/TenantTemplates",  IsGroup=false, RequiredPermissions=Array.Empty<string>(), ShowForSuperAdmin=false },
    };
}
