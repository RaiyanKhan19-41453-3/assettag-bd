using AssetTagBD.Domain.Common;

namespace AssetTagBD.Domain.Entities;

/// <summary>SLA thresholds for maintenance tickets or asset requests.</summary>
public sealed class EscalationPolicy : BaseEntity
{
    public Guid TenantId { get; set; }
    public string Name { get; set; } = string.Empty;
    /// <summary>Maintenance | AssetRequest</summary>
    public string EntityType { get; set; } = "Maintenance";
    public int WarningHours { get; set; } = 24;
    public int BreachHours { get; set; } = 72;
    public Guid EscalateToUserId { get; set; }
    public bool IsActive { get; set; } = true;
}
