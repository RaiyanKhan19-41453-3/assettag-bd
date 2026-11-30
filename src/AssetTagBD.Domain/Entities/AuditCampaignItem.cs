using AssetTagBD.Domain.Common;
using AssetTagBD.Domain.Enums;

namespace AssetTagBD.Domain.Entities;

/// <summary>One counted asset in a campaign. Unique per (campaign, asset) so
/// repeated scans are idempotent upserts rather than duplicate rows.</summary>
public sealed class AuditCampaignItem : BaseEntity
{
    public Guid TenantId { get; set; }
    public Guid CampaignId { get; set; }
    public Guid AssetId { get; set; }
    public AuditItemStatus Status { get; set; } = AuditItemStatus.Pending;
    public DateTime? CountedAt { get; set; }
    public Guid? CountedByUserId { get; set; }
    public string? Notes { get; set; }
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}
