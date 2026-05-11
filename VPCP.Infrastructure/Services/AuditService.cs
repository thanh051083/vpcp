using System.Text.Json;
using VPCP.Core.Entities;
using VPCP.Core.Interfaces;
using VPCP.Infrastructure.Data;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace VPCP.Infrastructure.Services;

public class AuditService : IAuditService
{
    private readonly AppDbContext _context;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly ITenantContext _tenantContext;
    private readonly ILogger<AuditService> _logger;

    public AuditService(AppDbContext context, IHttpContextAccessor httpContextAccessor,
        ITenantContext tenantContext, ILogger<AuditService> logger)
    {
        _context = context;
        _httpContextAccessor = httpContextAccessor;
        _tenantContext = tenantContext;
        _logger = logger;
    }

    public async Task LogAsync(string action, string? entityType = null, string? entityId = null,
        object? oldValues = null, object? newValues = null)
    {
        try
        {
            var httpContext = _httpContextAccessor.HttpContext;
            var userIdStr = httpContext?.User?.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            int? userId = userIdStr != null && int.TryParse(userIdStr, out var parsedUid) ? parsedUid : null;

            // Resolve TenantId: prefer TenantContext, fallback to user's actual TenantId
            // This handles the login case where middleware hasn't set the tenant yet
            var tenantId = _tenantContext.TenantId;
            if (tenantId == null && userId.HasValue)
            {
                tenantId = await _context.Users
                    .Where(u => u.Id == userId.Value)
                    .Select(u => u.TenantId)
                    .FirstOrDefaultAsync();
            }

            var log = new AuditLog
            {
                UserId = userId,
                UserName = httpContext?.User?.Identity?.Name,
                TenantId = tenantId,
                Action = action,
                EntityType = entityType,
                EntityId = entityId,
                OldValues = oldValues != null ? JsonSerializer.Serialize(oldValues) : null,
                NewValues = newValues != null ? JsonSerializer.Serialize(newValues) : null,
                IpAddress = GetClientIpAddress(httpContext),
                UserAgent = httpContext?.Request?.Headers["User-Agent"].ToString()
            };

            _context.AuditLogs.Add(log);
            await _context.SaveChangesAsync();

            _logger.LogDebug("Audit: {Action} by {User} on {Entity}",
                action, log.UserName ?? "(anonymous)", entityType ?? "-");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to write audit log: {Action} {EntityType} {EntityId}",
                action, entityType, entityId);
        }
    }

    private static string? GetClientIpAddress(HttpContext? httpContext)
    {
        if (httpContext == null) return null;
        var forwarded = httpContext.Request.Headers["X-Forwarded-For"].FirstOrDefault();
        if (!string.IsNullOrEmpty(forwarded))
            return forwarded.Split(',')[0].Trim();
        return httpContext.Connection.RemoteIpAddress?.ToString();
    }
}
