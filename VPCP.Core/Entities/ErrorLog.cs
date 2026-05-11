namespace VPCP.Core.Entities;

/// <summary>
/// Stores application errors — exceptions, 404s, 500s, etc.
/// System-level only, visible to SuperAdmin.
/// </summary>
public class ErrorLog
{
    public long Id { get; set; }
    public string Level { get; set; } = default!;         // Error, Warning, Critical
    public string Message { get; set; } = default!;
    public string? ExceptionType { get; set; }             // e.g. "NullReferenceException"
    public string? StackTrace { get; set; }
    public string? Source { get; set; }                    // e.g. "UsersController.Edit"
    public int? StatusCode { get; set; }                   // 404, 500, etc.
    public string? RequestPath { get; set; }               // /Users/Edit/123
    public string? RequestMethod { get; set; }             // GET, POST
    public string? QueryString { get; set; }
    public int? UserId { get; set; }
    public string? UserName { get; set; }
    public int? TenantId { get; set; }
    public string? IpAddress { get; set; }
    public string? UserAgent { get; set; }
    public DateTime Timestamp { get; set; } = DateTime.Now;
}
