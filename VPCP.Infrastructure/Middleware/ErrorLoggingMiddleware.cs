using System.Security.Claims;
using VPCP.Core.Entities;
using VPCP.Infrastructure.Data;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace VPCP.Infrastructure.Middleware;

/// <summary>
/// Catches unhandled exceptions and non-success HTTP status codes (404, 500, etc.)
/// and writes them to the ErrorLogs table.
/// Must be registered early in the pipeline (before UseRouting).
/// </summary>
public class ErrorLoggingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ErrorLoggingMiddleware> _logger;

    public ErrorLoggingMiddleware(RequestDelegate next, ILogger<ErrorLoggingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);

            // Log non-success status codes (404, 403, etc.) — skip redirects and normal responses.
            // Skip if this is an error handler re-execution (UseExceptionHandler / UseStatusCodePages)
            // to avoid double-logging the same error.
            var status = context.Response.StatusCode;
            if (status >= 400 && !IsErrorHandlerReExecution(context))
            {
                await WriteErrorLogAsync(context, status, level: status >= 500 ? "Error" : "Warning",
                    message: $"HTTP {status} {ReasonPhrase(status)}");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unhandled exception: {Message}", ex.Message);

            await WriteErrorLogAsync(context, 500, level: "Critical",
                message: ex.Message, exception: ex);

            // Re-throw to let the exception handler (UseExceptionHandler) render the error page
            throw;
        }
    }

    /// <summary>
    /// Detect if the current request is a re-execution by UseExceptionHandler or UseStatusCodePages.
    /// These set IExceptionHandlerPathFeature or IStatusCodeReExecuteFeature on the context.
    /// We must not double-log errors during re-execution.
    /// </summary>
    private static bool IsErrorHandlerReExecution(HttpContext context)
    {
        return context.Features.Get<Microsoft.AspNetCore.Diagnostics.IExceptionHandlerPathFeature>() != null
            || context.Features.Get<Microsoft.AspNetCore.Diagnostics.IStatusCodeReExecuteFeature>() != null;
    }

    private async Task WriteErrorLogAsync(HttpContext context, int statusCode,
        string level, string message, Exception? exception = null)
    {
        try
        {
            // Create a new scope to get a fresh DbContext (the current one may be broken after an exception)
            using var scope = context.RequestServices.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var userId = context.User?.FindFirstValue(ClaimTypes.NameIdentifier);

            var errorLog = new ErrorLog
            {
                Level = level,
                Message = message,
                ExceptionType = exception?.GetType().FullName,
                StackTrace = exception?.StackTrace,
                Source = exception?.TargetSite?.DeclaringType?.FullName,
                StatusCode = statusCode,
                RequestPath = context.Request.Path,
                RequestMethod = context.Request.Method,
                QueryString = context.Request.QueryString.HasValue ? context.Request.QueryString.Value : null,
                UserId = userId != null && int.TryParse(userId, out var parsedUid) ? parsedUid : null,
                UserName = context.User?.Identity?.Name,
                IpAddress = GetClientIp(context),
                UserAgent = context.Request.Headers["User-Agent"].ToString()
            };

            // Resolve TenantId from user if authenticated
            if (errorLog.UserId.HasValue)
            {
                errorLog.TenantId = await db.Users
                    .Where(u => u.Id == errorLog.UserId.Value)
                    .Select(u => u.TenantId)
                    .FirstOrDefaultAsync();
            }

            db.ErrorLogs.Add(errorLog);
            await db.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            // Error logging must never break the application
            _logger.LogError(ex, "Failed to write error log to database");
        }
    }

    private static string? GetClientIp(HttpContext context)
    {
        var forwarded = context.Request.Headers["X-Forwarded-For"].FirstOrDefault();
        if (!string.IsNullOrEmpty(forwarded))
            return forwarded.Split(',')[0].Trim();
        return context.Connection.RemoteIpAddress?.ToString();
    }

    private static string ReasonPhrase(int statusCode) => statusCode switch
    {
        400 => "Bad Request",
        401 => "Unauthorized",
        403 => "Forbidden",
        404 => "Not Found",
        405 => "Method Not Allowed",
        408 => "Request Timeout",
        429 => "Too Many Requests",
        500 => "Internal Server Error",
        502 => "Bad Gateway",
        503 => "Service Unavailable",
        _ => "Error"
    };
}
