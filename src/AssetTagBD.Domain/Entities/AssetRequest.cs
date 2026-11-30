using AssetTagBD.Domain.Common;
using AssetTagBD.Domain.Enums;

namespace AssetTagBD.Domain.Entities;

public sealed class AssetRequest : BaseEntity
{
    public Guid TenantId { get; set; }
    public Guid RequestedByUserId { get; set; }
    public AssetCategory? Category { get; set; }
    public string Description { get; set; } = string.Empty;
    public DateTime? NeededBy { get; set; }
    public AssetRequestStatus Status { get; set; } = AssetRequestStatus.Pending;
    public Guid? ReviewedByUserId { get; set; }
    public DateTime? ReviewedAt { get; set; }
    public string? DecisionNotes { get; set; }
    public Guid? CreatedAssetId { get; set; }
    /// <summary>Redacted from audit logs by the allowlist redactor.</summary>
    public string? SignatureDataUrl { get; set; }
}
