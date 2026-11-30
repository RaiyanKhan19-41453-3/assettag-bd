using AssetTagBD.Domain.Common;
using AssetTagBD.Domain.Enums;

namespace AssetTagBD.Domain.Entities;

public sealed class AuditCampaign : BaseEntity
{
    public Guid TenantId { get; set; }
    public string Name { get; set; } = string.Empty;
    public AuditCampaignStatus Status { get; set; } = AuditCampaignStatus.Draft;
    public DateTime StartedAt { get; set; } = DateTime.UtcNow;
    public DateTime? CompletedAt { get; set; }
    public Guid CreatedByUserId { get; set; }
    public string? Notes { get; set; }
}
