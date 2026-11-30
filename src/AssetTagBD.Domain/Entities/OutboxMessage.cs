using AssetTagBD.Domain.Common;

namespace AssetTagBD.Domain.Entities;

/// <summary>Transactional outbox: side effects (email, webhook, notifications)
/// are committed with the command and delivered by an idempotent worker.</summary>
public sealed class OutboxMessage : BaseEntity
{
    public Guid TenantId { get; set; }
    public string EventType { get; set; } = string.Empty;
    public string PayloadJson { get; set; } = string.Empty;
    public DateTime OccurredAt { get; set; } = DateTime.UtcNow;
    public DateTime? ProcessedAt { get; set; }
    public int Attempts { get; set; }
    public string? LastError { get; set; }
}
