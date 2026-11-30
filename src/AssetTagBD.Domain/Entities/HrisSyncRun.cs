using AssetTagBD.Domain.Common;

namespace AssetTagBD.Domain.Entities;

public sealed class HrisSyncRun : BaseEntity
{
    public Guid TenantId { get; set; }
    public DateTime StartedAt { get; set; } = DateTime.UtcNow;
    public DateTime? FinishedAt { get; set; }
    public int Created { get; set; }
    public int Updated { get; set; }
    public int Deactivated { get; set; }
    public int Skipped { get; set; }
    public string? ErrorsJson { get; set; }
    public string Status { get; set; } = "Running";
    public Guid InitiatedByUserId { get; set; }
}
