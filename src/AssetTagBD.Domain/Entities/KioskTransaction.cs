using AssetTagBD.Domain.Common;

namespace AssetTagBD.Domain.Entities;

/// <summary>A supervised self-service checkout with optional photo proof.</summary>
public sealed class KioskTransaction : BaseEntity
{
    public Guid TenantId { get; set; }
    public Guid AssetId { get; set; }
    public Guid UserId { get; set; }
    public Guid OperatorUserId { get; set; }
    public Guid? AssignmentId { get; set; }
    public string? PhotoDataUrl { get; set; }
    public string? Notes { get; set; }
    public DateTime CheckedOutAt { get; set; } = DateTime.UtcNow;
    public DateTime? ReturnedAt { get; set; }
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}
