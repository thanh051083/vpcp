using VPCP.Core.Interfaces;

namespace VPCP.Infrastructure.Services;

public class TenantContext : ITenantContext
{
    public int? TenantId { get; private set; }
    public string? TenantName { get; private set; }
    public int? StationId { get; private set; }
    public string? StationName { get; private set; }
    public bool IsSuperAdmin { get; private set; }
    public bool IsTenantAdmin { get; private set; }
    public int SyncModeDanhMuc { get; private set; }
    public int SyncModeCapPhoi { get; private set; }

    public void SetTenant(int? tenantId, string? tenantName)
    {
        TenantId = tenantId;
        TenantName = tenantName;
    }

    public void SetStation(int? stationId, string? stationName)
    {
        StationId = stationId;
        StationName = stationName;
    }

    public void SetSuperAdmin(bool isSuperAdmin)
    {
        IsSuperAdmin = isSuperAdmin;
    }

    public void SetTenantAdmin(bool isTenantAdmin)
    {
        IsTenantAdmin = isTenantAdmin;
    }

    public void SetSyncModes(int syncModeDanhMuc, int syncModeCapPhoi)
    {
        SyncModeDanhMuc = syncModeDanhMuc;
        SyncModeCapPhoi = syncModeCapPhoi;
    }
}
