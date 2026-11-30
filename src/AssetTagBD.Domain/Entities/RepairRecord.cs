using AssetTagBD.Domain.Common;

namespace AssetTagBD.Domain.Entities;

public sealed class RepairRecord : BaseEntity
{
    public Guid TenantId { get; set; }
    public Guid AssetId { get; set; }
    public Guid? VendorId { get; set; }
    public string Description { get; set; } = string.Empty;
    public DateTime SentDate { get; set; } = DateTime.UtcNow;
    public DateTime? ReturnedDate { get; set; }
    public decimal? Cost { get; set; }
    /// <summary>InRepair | Returned | Unrepairable</summary>
    public string Status { get; set; } = "InRepair";
}
