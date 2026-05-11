namespace VPCP.Core.Entities;

// NOT BaseEntity — composite PK (TenantId, ButtonIndex), no audit trail needed
public class TenantButtonMapping
{
    public int TenantId { get; set; }            // PK part 1
    public int ButtonIndex { get; set; }         // PK part 2: values 1, 2, 3, or 4
    public Guid? TenantTemplateId { get; set; }  // nullable FK → TenantTemplate.Id; null = button hidden (D-09)
}
