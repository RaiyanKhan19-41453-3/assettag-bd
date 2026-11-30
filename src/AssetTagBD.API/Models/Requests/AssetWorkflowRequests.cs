using System.Text.Json;
using AssetTagBD.Domain.Enums;

namespace AssetTagBD.API.Models.Requests;

public sealed record TransferAssetRequest(
    Guid ToUserId,
    string? ConditionNotes,
    string? SignatureDataUrl,
    DateTime? DueDate);

public sealed record DisposeAssetRequest(string Reason, DateTime? DisposedAt = null);

public sealed record CreateAssetApiRequest(
    string? AssetTag,
    string Name,
    AssetCategory Category,
    string? SerialNumber,
    DateTime PurchaseDate,
    DateTime? WarrantyExpiryDate,
    decimal? PurchaseCost,
    Guid? VendorId,
    Guid? LocationId,
    Guid? DepartmentId,
    string? Barcode,
    int? UsefulLifeMonths,
    JsonElement? CustomFieldValues);

public sealed record UpdateAssetApiRequest(
    string Name,
    AssetCategory Category,
    string? SerialNumber,
    DateTime PurchaseDate,
    DateTime? WarrantyExpiryDate,
    AssetStatus Status,
    decimal? PurchaseCost,
    Guid? VendorId,
    Guid? LocationId,
    Guid? DepartmentId,
    string? Barcode,
    int? UsefulLifeMonths,
    JsonElement? CustomFieldValues);

/// <summary>Accepts both { key: value } maps and arrays of { key|name|definitionId, value }.</summary>
public static class CustomFieldValuesParser
{
    public static Dictionary<string, string>? Parse(JsonElement? element)
    {
        if (!element.HasValue || element.Value.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (element.Value.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in element.Value.EnumerateObject())
            {
                values[property.Name] = property.Value.ToString();
            }
        }
        else if (element.Value.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in element.Value.EnumerateArray())
            {
                var key = ReadString(item, "key") ?? ReadString(item, "name") ??
                          ReadString(item, "definitionId");
                var value = ReadString(item, "value");
                if (!string.IsNullOrWhiteSpace(key) && value is not null)
                {
                    values[key] = value;
                }
            }
        }

        return values.Count == 0 ? null : values;
    }

    private static string? ReadString(JsonElement item, string name)
    {
        if (item.ValueKind != JsonValueKind.Object) return null;
        foreach (var property in item.EnumerateObject())
        {
            if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase) &&
                property.Value.ValueKind == JsonValueKind.String)
            {
                return property.Value.GetString();
            }
        }
        return null;
    }
}
