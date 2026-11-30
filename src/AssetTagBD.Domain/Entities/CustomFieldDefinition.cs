using AssetTagBD.Domain.Common;
using AssetTagBD.Domain.Enums;

namespace AssetTagBD.Domain.Entities;

public sealed class CustomFieldDefinition : BaseEntity
{
    public Guid TenantId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Key { get; set; } = string.Empty;
    public CustomFieldType FieldType { get; set; } = CustomFieldType.Text;
    public string? OptionsJson { get; set; }
    public bool IsRequired { get; set; }
    public bool IsActive { get; set; } = true;
    public AssetCategory? Category { get; set; }
}
