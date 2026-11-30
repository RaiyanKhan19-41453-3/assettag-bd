using AssetTagBD.Domain.Common;

namespace AssetTagBD.Domain.Entities;

/// <summary>Machine credential for integrations. Only a SHA-256 hash is stored;
/// the raw value is shown once at creation.</summary>
public sealed class ApiKey : BaseEntity
{
    public Guid TenantId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string KeyHash { get; set; } = string.Empty;
    public string Prefix { get; set; } = string.Empty;
    public Guid CreatedByUserId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? RevokedAt { get; set; }
    public DateTime? LastUsedAt { get; set; }

    /// <summary>Optional expiry; keys without one never expire.</summary>
    public DateTime? ExpiresAt { get; set; }

    /// <summary>Read-only keys cannot perform state-changing requests.</summary>
    public bool IsReadonly { get; set; }
}
