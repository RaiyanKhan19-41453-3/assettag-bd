using AssetTagBD.Domain.Common;

namespace AssetTagBD.Domain.Entities;

public sealed class WarrantyClaim : BaseEntity
{
    public Guid TenantId { get; set; }
    public Guid AssetId { get; set; }
    public Guid? VendorId { get; set; }
    public string ClaimNumber { get; set; } = string.Empty;
    public DateTime ClaimDate { get; set; } = DateTime.UtcNow;
    public string Description { get; set; } = string.Empty;
    /// <summary>Open | Approved | Rejected | Resolved</summary>
    public string Status { get; set; } = "Open";
    public decimal? ClaimAmount { get; set; }
    public string? Resolution { get; set; }
    public DateTime? ResolvedAt { get; set; }
}
