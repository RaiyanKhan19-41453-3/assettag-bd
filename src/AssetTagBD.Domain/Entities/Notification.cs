using AssetTagBD.Domain.Common;
using AssetTagBD.Domain.Enums;

namespace AssetTagBD.Domain.Entities;

public sealed class Notification : BaseEntity
{
    public Guid TenantId { get; set; }
    /// <summary>Null means the notification is visible to the whole tenant.</summary>
    public Guid? UserId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public NotificationType Type { get; set; } = NotificationType.System;
    public bool IsRead { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public string? EntityType { get; set; }
    public Guid? EntityId { get; set; }
}
