namespace VPCP.Core.Constants;

/// <summary>
/// Well-known system setting keys.
/// </summary>
public static class SettingKeys
{
    public const string LogoUrl = "System.LogoUrl";
    public const string FaviconUrl = "System.FaviconUrl";
    public const string SiteName = "System.SiteName";

    // SMTP
    public const string SmtpHost = "Smtp.Host";
    public const string SmtpPort = "Smtp.Port";
    public const string SmtpUsername = "Smtp.Username";
    public const string SmtpPassword = "Smtp.Password";
    public const string SmtpUseSsl = "Smtp.UseSsl";
    public const string SmtpFromEmail = "Smtp.FromEmail";
    public const string SmtpFromName = "Smtp.FromName";

    // Audit
    public const string AuditRetentionDays = "Audit.RetentionDays";
}
