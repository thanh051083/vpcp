namespace VPCP.Core.Entities;

public class TenantTemplate : BaseEntity
{
    public int TenantId { get; set; }
    public string FileName { get; set; } = "";        // original uploaded filename (display only)
    public string DisplayName { get; set; } = "";     // user-chosen name → used as export button label (D-10)
    public string StoredName { get; set; } = "";      // {Guid}.docx — actual filename on disk
    public long FileSizeBytes { get; set; }
    public DateTime UploadedAt { get; set; } = DateTime.Now;
    public int UploadedByUserId { get; set; }
    // IsDeleted inherited from BaseEntity — soft-delete (D-15 pattern: deletions hide, not destroy)
}
