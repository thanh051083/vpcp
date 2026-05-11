using VPCP.Core.Entities;
using VPCP.Core.Interfaces;
using VPCP.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace VPCP.Infrastructure.Services;

public class SystemSettingService : ISystemSettingService
{
    private readonly AppDbContext _context;
    private readonly IMemoryCache _cache;
    private const string CacheKey = "system_settings_all";
    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(10);

    public SystemSettingService(AppDbContext context, IMemoryCache cache)
    {
        _context = context;
        _cache = cache;
    }

    public async Task<string?> GetAsync(string key)
    {
        var all = await GetAllAsync();
        return all.GetValueOrDefault(key);
    }

    public async Task<Dictionary<string, string?>> GetAllAsync()
    {
        if (_cache.TryGetValue(CacheKey, out Dictionary<string, string?>? cached) && cached != null)
            return cached;

        var settings = await _context.SystemSettings
            .AsNoTracking()
            .ToDictionaryAsync(s => s.Key, s => s.Value);

        _cache.Set(CacheKey, settings, CacheDuration);
        return settings;
    }

    public async Task SetAsync(string key, string? value, string? updatedBy = null)
    {
        var setting = await _context.SystemSettings.FindAsync(key);
        if (setting == null)
        {
            setting = new SystemSetting { Key = key };
            _context.SystemSettings.Add(setting);
        }
        setting.Value = value;
        setting.UpdatedAt = DateTime.Now;
        setting.UpdatedBy = updatedBy;
        await _context.SaveChangesAsync();
        _cache.Remove(CacheKey);
    }

    public async Task SetManyAsync(Dictionary<string, string?> settings, string? updatedBy = null)
    {
        foreach (var (key, value) in settings)
        {
            var setting = await _context.SystemSettings.FindAsync(key);
            if (setting == null)
            {
                setting = new SystemSetting { Key = key };
                _context.SystemSettings.Add(setting);
            }
            setting.Value = value;
            setting.UpdatedAt = DateTime.Now;
            setting.UpdatedBy = updatedBy;
        }
        await _context.SaveChangesAsync();
        _cache.Remove(CacheKey);
    }
}
