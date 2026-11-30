using AssetTagBD.Domain.Common;

namespace AssetTagBD.Domain.Entities;

public sealed class Vendor : BaseEntity
{
    public Guid TenantId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? ContactEmail { get; set; }
    public string? Phone { get; set; }
    public string? Address { get; set; }
}
