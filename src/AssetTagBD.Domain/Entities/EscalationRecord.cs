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

    /// <summary>Policy that raised this escalation, so multiple policies on the
    /// same entity type can each fire once.</summary>
    public Guid EscalationPolicyId { get; set; }

    public Guid? NotifiedUserId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
