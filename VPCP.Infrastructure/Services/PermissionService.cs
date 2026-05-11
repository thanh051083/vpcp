using VPCP.Core.Constants;
using VPCP.Core.Interfaces;
using VPCP.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace VPCP.Infrastructure.Services;

public class PermissionService : IPermissionService
{
    private readonly AppDbContext _context;
    private readonly IMemoryCache _cache;
    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(5);

    public PermissionService(AppDbContext context, IMemoryCache cache)
    {
        _context = context;
        _cache = cache;
    }

    public async Task<bool> HasPermissionAsync(int userId, string permissionCode)
    {
        var permissions = await GetUserPermissionsAsync(userId);
        return permissions.Contains(permissionCode);
    }

    public async Task<IList<string>> GetUserPermissionsAsync(int userId)
    {
        var cacheKey = $"user_permissions_{userId}";
        if (_cache.TryGetValue(cacheKey, out IList<string>? cached) && cached != null)
            return cached;

        var user = await _context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId);
        if (user == null) return Array.Empty<string>();

        // SuperAdmin: ALL permissions (system + tenant)
        var isSuperAdmin = await _context.UserRoles
            .AnyAsync(ur => ur.UserId == userId &&
                _context.Roles.Any(r => r.Id == ur.RoleId && r.Name == SystemRoles.SuperAdmin));

        if (isSuperAdmin)
        {
            var all = await _context.Permissions.Select(p => p.Code).ToListAsync();
            _cache.Set(cacheKey, (IList<string>)all, CacheDuration);
            return all;
        }

        // TenantAdmin: ALL permissions from the tenant's pool
        var isTenantAdmin = await _context.UserRoles
            .AnyAsync(ur => ur.UserId == userId &&
                _context.Roles.Any(r => r.Id == ur.RoleId && r.Name == SystemRoles.TenantAdmin));

        if (isTenantAdmin && user.TenantId.HasValue)
        {
            var tenantPerms = await _context.TenantPermissions
                .Where(tp => tp.TenantId == user.TenantId.Value)
                .Join(_context.Permissions, tp => tp.PermissionId, p => p.Id, (tp, p) => p.Code)
                .ToListAsync();
            _cache.Set(cacheKey, (IList<string>)tenantPerms, CacheDuration);
            return tenantPerms;
        }

        // Regular user: permissions from direct role assignments + group→role chain
        var directRolePermissions = await _context.UserRoles
            .Where(ur => ur.UserId == userId)
            .Join(_context.RolePermissions, ur => ur.RoleId, rp => rp.RoleId, (ur, rp) => rp.PermissionId)
            .Join(_context.Permissions, pid => pid, p => p.Id, (pid, p) => p.Code)
            .ToListAsync();

        var groupPermissions = await _context.UserGroups
            .Where(ug => ug.UserId == userId)
            .Join(_context.GroupRoles, ug => ug.GroupId, gr => gr.GroupId, (ug, gr) => gr.RoleId)
            .Join(_context.RolePermissions, rid => rid, rp => rp.RoleId, (rid, rp) => rp.PermissionId)
            .Join(_context.Permissions, pid => pid, p => p.Id, (pid, p) => p.Code)
            .ToListAsync();

        var allPermissions = directRolePermissions
            .Union(groupPermissions)
            .Distinct()
            .ToList();

        // Filter: regular tenant users can only have permissions from the tenant's pool
        if (user.TenantId.HasValue)
        {
            var tenantPool = await _context.TenantPermissions
                .Where(tp => tp.TenantId == user.TenantId.Value)
                .Join(_context.Permissions, tp => tp.PermissionId, p => p.Id, (tp, p) => p.Code)
                .ToListAsync();

            allPermissions = allPermissions.Where(p => tenantPool.Contains(p)).ToList();
        }

        _cache.Set(cacheKey, (IList<string>)allPermissions, CacheDuration);
        return allPermissions;
    }
}
