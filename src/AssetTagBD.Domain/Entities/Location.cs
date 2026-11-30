using AssetTagBD.Domain.Common;

namespace AssetTagBD.Domain.Entities;

/// <summary>A physical place (office, floor, room) belonging to a tenant.</summary>
public sealed class Location : BaseEntity
{
    public Guid TenantId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Code { get; set; }
    public string? Address { get; set; }
    public Guid? ParentId { get; set; }
    public bool IsActive { get; set; } = true;
}
