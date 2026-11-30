using AssetTagBD.Domain.Common;

namespace AssetTagBD.Domain.Entities;

public sealed class RetentionPolicy : BaseEntity
{
    public Guid TenantId { get; set; }
    /// <summary>Notification | Outbox | WebhookDelivery | Audit</summary>
    public string EntityType { get; set; } = string.Empty;
    public int RetentionDays { get; set; } = 365;
    public bool IsActive { get; set; } = true;
}
