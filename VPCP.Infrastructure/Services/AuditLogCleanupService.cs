using VPCP.Core.Constants;
using VPCP.Core.Interfaces;
using VPCP.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace VPCP.Infrastructure.Services;

/// <summary>
/// Background service that periodically cleans up old audit logs
/// based on the configured retention period in SystemSettings.
/// Runs once per hour.
/// </summary>
public class AuditLogCleanupService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<AuditLogCleanupService> _logger;
    private static readonly TimeSpan Interval = TimeSpan.FromHours(1);

    public AuditLogCleanupService(IServiceScopeFactory scopeFactory,
        ILogger<AuditLogCleanupService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Audit log cleanup service started");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await CleanupAsync();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error during audit log cleanup");
            }

            await Task.Delay(Interval, stoppingToken);
        }
    }

    private async Task CleanupAsync()
    {
        using var scope = _scopeFactory.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var settingService = scope.ServiceProvider.GetRequiredService<ISystemSettingService>();

        var retentionStr = await settingService.GetAsync(SettingKeys.AuditRetentionDays);
        if (!int.TryParse(retentionStr, out var retentionDays) || retentionDays <= 0)
        {
            // Default: disabled (0 or not set means no auto-cleanup)
            return;
        }

        var cutoff = DateTime.Now.AddDays(-retentionDays);
        var deleted = await context.AuditLogs
            .Where(a => a.Timestamp < cutoff)
            .ExecuteDeleteAsync();

        if (deleted > 0)
        {
            _logger.LogInformation("Cleaned up {Count} audit log entries older than {Days} days",
                deleted, retentionDays);

            // Log the cleanup action itself
            context.AuditLogs.Add(new Core.Entities.AuditLog
            {
                Action = AuditActions.CleanupAuditLogs,
                EntityType = "AuditLog",
                NewValues = $"{{\"deleted\":{deleted},\"retentionDays\":{retentionDays}}}",
                Timestamp = DateTime.Now
            });
            await context.SaveChangesAsync();
        }
    }
}
