using AssetTagBD.Domain.Common;

namespace AssetTagBD.Domain.Entities;

/// <summary>A photo or document attached to an asset. Stored in the tenant database
/// with a hard 5 MB cap; migrate to object storage if volumes grow.</summary>
public sealed class AssetFile : BaseEntity
{
    public Guid TenantId { get; set; }
    public Guid AssetId { get; set; }
    public string FileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long SizeBytes { get; set; }

    /// <summary>Tenant-scoped key in MinIO. This is the only content reference.</summary>
    public string ObjectKey { get; set; } = string.Empty;

    /// <summary>Legacy inline bytes from before MinIO. Kept temporarily so a
    /// startup migrator can upload them; never written by new code.</summary>
    public byte[]? Content { get; set; }

    public string Kind { get; set; } = "Document";
    public Guid UploadedByUserId { get; set; }
    public DateTime UploadedAt { get; set; } = DateTime.UtcNow;
}
