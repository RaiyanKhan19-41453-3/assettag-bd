using AssetTagBD.Domain.Common;

namespace AssetTagBD.Domain.Entities;

public sealed class AssetCustomFieldValue : BaseEntity
{
    public Guid TenantId { get; set; }
    public Guid AssetId { get; set; }
    public Guid DefinitionId { get; set; }
    public string? Value { get; set; }
}
