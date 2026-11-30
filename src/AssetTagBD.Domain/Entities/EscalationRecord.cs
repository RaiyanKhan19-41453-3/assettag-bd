using AssetTagBD.Domain.Common;

namespace AssetTagBD.Domain.Entities;

/// <summary>One SLA level already raised for an entity, so workers never repeat it.</summary>
public sealed class EscalationRecord : BaseEntity
{
    public Guid TenantId { get; set; }
    public string EntityType { get; set; } = string.Empty;
    public Guid EntityId { get; set; }
    /// <summary>Warning | Breach</summary>
    public string Level { get; set; } = "Warning";
    public Guid? NotifiedUserId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
