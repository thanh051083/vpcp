namespace VPCP.Web.Models;

public class ErrorViewModel
{
    public string? RequestId { get; set; }
    public bool ShowRequestId => !string.IsNullOrEmpty(RequestId);
    public int StatusCode { get; set; }
    public string? Message { get; set; }

    // ── Friendly error classification ──

    /// <summary>
    /// User-friendly title for the error (e.g. "Không thể kết nối cơ sở dữ liệu").
    /// </summary>
    public string Title { get; set; } = "Đã xảy ra lỗi";

    /// <summary>
    /// User-friendly description explaining what happened and what the user can do.
    /// </summary>
    public string Description { get; set; } = "Đã xảy ra lỗi không mong muốn. Vui lòng thử lại sau.";

    /// <summary>
    /// Tabler icon class for the error type (e.g. "ti-database-off", "ti-wifi-off").
    /// </summary>
    public string Icon { get; set; } = "ti-alert-triangle";

    /// <summary>
    /// CSS color variable for the icon (e.g. "var(--tblr-danger)").
    /// </summary>
    public string IconColor { get; set; } = "var(--tblr-warning)";

    /// <summary>
    /// Error category for grouping (database, network, auth, notfound, server, unknown).
    /// </summary>
    public string Category { get; set; } = "unknown";

    /// <summary>
    /// Suggested actions the user can take.
    /// </summary>
    public List<string> Suggestions { get; set; } = new();

    /// <summary>
    /// Technical details — only shown in Development or to SuperAdmin.
    /// </summary>
    public string? TechnicalDetail { get; set; }

    /// <summary>
    /// Exception type name — only shown in Development or to SuperAdmin.
    /// </summary>
    public string? ExceptionType { get; set; }

    /// <summary>
    /// Whether to show technical details panel.
    /// </summary>
    public bool ShowTechnicalDetails { get; set; }

    /// <summary>
    /// Timestamp of the error occurrence.
    /// </summary>
    public DateTime Timestamp { get; set; } = DateTime.Now;
}
