using AssetTagBD.Domain.Entities;
using AssetTagBD.Domain.Enums;

namespace AssetTagBD.Application.DTOs.CustomFields;

public sealed record CustomFieldDefinitionDto(
    Guid Id,
    string Name,
    string Key,
    CustomFieldType FieldType,
    string? OptionsJson,
    bool IsRequired,
    bool IsActive,
    AssetCategory? Category)
{
    public static CustomFieldDefinitionDto FromEntity(CustomFieldDefinition entity) =>
        new(entity.Id, entity.Name, entity.Key, entity.FieldType, entity.OptionsJson,
            entity.IsRequired, entity.IsActive, entity.Category);
}
