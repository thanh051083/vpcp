namespace VPCP.Core.Interfaces;

public interface ISystemSettingService
{
    Task<string?> GetAsync(string key);
    Task<Dictionary<string, string?>> GetAllAsync();
    Task SetAsync(string key, string? value, string? updatedBy = null);
    Task SetManyAsync(Dictionary<string, string?> settings, string? updatedBy = null);
}
