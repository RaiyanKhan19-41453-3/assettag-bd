using AssetTagBD.Domain.Common;

namespace AssetTagBD.Domain.Entities;

/// <summary>Shared, database-backed rate-limit window (works across replicas).</summary>
public sealed class RateLimitCounter : BaseEntity
{
    public string Key { get; set; } = string.Empty;
    public DateTime WindowStart { get; set; }
    public int Count { get; set; }
}
