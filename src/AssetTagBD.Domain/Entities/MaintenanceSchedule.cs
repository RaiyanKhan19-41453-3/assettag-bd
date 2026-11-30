using AssetTagBD.Domain.Common;

namespace AssetTagBD.Domain.Entities;

public sealed class MaintenanceSchedule : BaseEntity
{
    public Guid TenantId { get; set; }
    public Guid AssetId { get; set; }
    public string Title { get; set; } = string.Empty;
    public int IntervalDays { get; set; }
    public DateTime NextDueDate { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime? LastGeneratedAt { get; set; }
}
