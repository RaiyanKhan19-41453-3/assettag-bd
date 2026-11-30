using System.Globalization;
using System.Text.Json;
using AssetTagBD.Application.Common.Interfaces;
using AssetTagBD.Domain.Entities;
using AssetTagBD.Domain.Enums;

namespace AssetTagBD.Application.Features.Assets;

internal static class AssetCustomFieldWriter
{
    /// <summary>
    /// Maps supplied keys/ids to definitions, validates values by field type,
    /// enforces required fields and select options, and never truncates silently.
    /// </summary>
    public static async Task<(IReadOnlyList<AssetCustomFieldValue> Values, string? Error)> ValidateAndBuildAsync(
        ICustomFieldRepository customFields,
        AssetCategory category,
        Guid assetId,
        Guid tenantId,
        IReadOnlyDictionary<string, string>? input,
        CancellationToken cancellationToken)
    {
        var definitions = await customFields.GetForCategoryAsync(category, cancellationToken);
        var idsByKey = definitions.ToDictionary(d => d.Key, d => d.Id, StringComparer.OrdinalIgnoreCase);
        var idsByDefinitionId = definitions.ToDictionary(d => d.Id.ToString(), d => d.Id);

        var values = new List<AssetCustomFieldValue>();
        var errors = new List<string>();
        foreach (var (key, rawValue) in input ?? new Dictionary<string, string>())
        {
            var definitionId = idsByKey.TryGetValue(key, out var byKey)
                ? byKey
                : idsByDefinitionId.TryGetValue(key, out var byId) ? byId : Guid.Empty;
            if (definitionId == Guid.Empty)
            {
                errors.Add($"Unknown custom field '{key}'.");
                continue;
            }

            var definition = definitions.First(d => d.Id == definitionId);
            if (rawValue is null)
            {
                errors.Add($"Custom field '{definition.Name}' cannot be null.");
                continue;
            }
            if (rawValue.Length > 2000)
            {
                errors.Add($"Custom field '{definition.Name}' exceeds 2000 characters.");
                continue;
            }
            if (definition.IsRequired && string.IsNullOrWhiteSpace(rawValue))
            {
                errors.Add($"Custom field '{definition.Name}' is required.");
                continue;
            }
            if (!ValueMatchesType(definition, rawValue, out var typeError))
            {
                errors.Add($"Custom field '{definition.Name}': {typeError}");
                continue;
            }

            values.Add(new AssetCustomFieldValue
            {
                TenantId = tenantId,
                AssetId = assetId,
                DefinitionId = definitionId,
                Value = rawValue
            });
        }

        var missing = definitions
            .Where(d => d.IsRequired && values.All(v => v.DefinitionId != d.Id))
            .Select(d => d.Name);
        errors.AddRange(missing.Select(name => $"Missing required custom fields: {name}."));

        return errors.Count > 0
            ? (Array.Empty<AssetCustomFieldValue>(), string.Join(" ", errors))
            : (values, null);
    }

    private static bool ValueMatchesType(
        CustomFieldDefinition definition, string value, out string error)
    {
        error = string.Empty;
        if (string.IsNullOrWhiteSpace(value)) return true;
        switch (definition.FieldType)
        {
            case CustomFieldType.Number:
                if (decimal.TryParse(value, NumberStyles.Any, CultureInfo.InvariantCulture, out _)) return true;
                error = "must be a number";
                return false;
            case CustomFieldType.Date:
                if (DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.None, out _)) return true;
                error = "must be a date";
                return false;
            case CustomFieldType.Boolean:
                if (bool.TryParse(value, out _)) return true;
                error = "must be true or false";
                return false;
            case CustomFieldType.Select:
                if (OptionsContain(definition.OptionsJson, value)) return true;
                error = "is not one of the allowed options";
                return false;
            default:
                return true;
        }
    }

    private static bool OptionsContain(string? optionsJson, string value)
    {
        if (string.IsNullOrWhiteSpace(optionsJson)) return true;
        try
        {
            using var document = JsonDocument.Parse(optionsJson);
            return document.RootElement.EnumerateArray()
                .Any(option => string.Equals(option.GetString(), value, StringComparison.OrdinalIgnoreCase));
        }
        catch (JsonException)
        {
            return true;
        }
    }
}
