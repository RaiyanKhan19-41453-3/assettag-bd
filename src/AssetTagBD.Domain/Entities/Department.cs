using AssetTagBD.Domain.Common;

namespace AssetTagBD.Domain.Entities;

public sealed class Department : BaseEntity
{
    public Guid TenantId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Code { get; set; }
    public bool IsActive { get; set; } = true;
}
