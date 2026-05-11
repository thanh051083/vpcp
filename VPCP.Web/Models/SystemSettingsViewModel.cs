using System.ComponentModel.DataAnnotations;

namespace VPCP.Web.Models;

public class SystemSettingsViewModel
{
    // Branding
    public string? LogoUrl { get; set; }
    public string? FaviconUrl { get; set; }

    [Display(Name = "Tên hệ thống")]
    public string? SiteName { get; set; }

    // SMTP
    [Display(Name = "SMTP Host")]
    public string? SmtpHost { get; set; }

    [Display(Name = "SMTP Port")]
    [Range(1, 65535)]
    public int? SmtpPort { get; set; }

    [Display(Name = "Tên đăng nhập SMTP")]
    public string? SmtpUsername { get; set; }

    [Display(Name = "Mật khẩu SMTP")]
    [DataType(DataType.Password)]
    public string? SmtpPassword { get; set; }

    [Display(Name = "Sử dụng SSL")]
    public bool SmtpUseSsl { get; set; }

    [Display(Name = "Email gửi")]
    [EmailAddress]
    public string? SmtpFromEmail { get; set; }

    [Display(Name = "Tên người gửi")]
    public string? SmtpFromName { get; set; }

    // Audit
    [Display(Name = "Tự động xóa nhật ký sau (ngày)")]
    [Range(0, 3650, ErrorMessage = "Giá trị từ 0 đến 3650 (0 = không tự xóa)")]
    public int AuditRetentionDays { get; set; }
}
