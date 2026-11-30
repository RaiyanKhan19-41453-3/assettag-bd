using AssetTagBD.Domain.Common;

namespace AssetTagBD.Domain.Entities;

public sealed class WebhookDelivery : BaseEntity
{
    public Guid TenantId { get; set; }
    public Guid WebhookId { get; set; }

    /// <summary>The outbox message this delivery belongs to; part of the
    /// idempotency key that prevents duplicate webhook side effects.</summary>
    public Guid OutboxMessageId { get; set; }

    public string EventType { get; set; } = string.Empty;
    public string PayloadJson { get; set; } = string.Empty;
    public int? StatusCode { get; set; }
    public bool Success { get; set; }
    public DateTime AttemptedAt { get; set; } = DateTime.UtcNow;
}
