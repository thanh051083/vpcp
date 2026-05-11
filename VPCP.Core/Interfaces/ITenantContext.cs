namespace VPCP.Core.Interfaces;

public interface ITenantContext
{
    int? TenantId { get; }
    string? TenantName { get; }
    int? StationId { get; }
    string? StationName { get; }
    bool IsSuperAdmin { get; }
    bool IsTenantAdmin { get; }

    /// <summary>
    /// Sync mode for danh mục (KhachHang, DuAn, Xe, PhuGia, DatHang).
    /// 0 = Không đồng bộ, 1 = Từ trạm (readonly), 2 = Từ máy chủ (editable).
    /// When SyncModeDanhMuc == 1, CRUD on danh mục entities must be blocked.
    /// </summary>
    int SyncModeDanhMuc { get; }

    /// <summary>
    /// Sync mode for cấp phối (MacBeTong).
    /// 0 = Không đồng bộ, 1 = Từ trạm (readonly), 2 = Từ máy chủ (editable).
    /// When SyncModeCapPhoi == 1, CRUD on MacBeTong entities must be blocked.
    /// </summary>
    int SyncModeCapPhoi { get; }

    /// <summary>
    /// Whether danh mục editing is allowed (SyncModeDanhMuc != 1).
    /// Convenience property — true when sync is "Không đồng bộ" (0) or "Từ máy chủ" (2).
    /// </summary>
    bool CanEditDanhMuc => SyncModeDanhMuc != 1;

    /// <summary>
    /// Whether cấp phối editing is allowed (SyncModeCapPhoi != 1).
    /// </summary>
    bool CanEditCapPhoi => SyncModeCapPhoi != 1;

    void SetTenant(int? tenantId, string? tenantName);
}
