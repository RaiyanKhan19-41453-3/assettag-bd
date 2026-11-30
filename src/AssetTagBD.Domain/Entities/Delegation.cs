using AssetTagBD.Domain.Common;

namespace AssetTagBD.Domain.Entities;

/// <summary>Temporary approval/delegation window between two users.</summary>
public sealed class Delegation : BaseEntity
{
    public Guid TenantId { get; set; }
    public Guid FromUserId { get; set; }
    public Guid ToUserId { get; set; }
    public DateTime StartsAt { get; set; }
    public DateTime EndsAt { get; set; }
    public string? Reason { get; set; }
    public bool IsActive { get; set; } = true;
}
