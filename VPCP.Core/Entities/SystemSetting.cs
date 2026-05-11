namespace VPCP.Core.Entities;

/// <summary>
/// Key-value system settings. Singleton per key.
/// Used for logo, favicon, SMTP config, etc.
/// </summary>
public class SystemSetting
{
    public string Key { get; set; } = default!;
    public string? Value { get; set; }
    public string? Description { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.Now;
    public string? UpdatedBy { get; set; }
}
