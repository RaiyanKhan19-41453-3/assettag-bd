using AssetTagBD.Application.Common.Interfaces;
using AssetTagBD.Domain.Entities;
using AssetTagBD.Domain.Enums;

namespace AssetTagBD.Application.DTOs.Assets;

public sealed record AssetDto(
    Guid Id,
    string AssetTag,
    string Name,
    AssetCategory Category,
    string? SerialNumber,
    DateTime PurchaseDate,
    DateTime? WarrantyExpiryDate,
    AssetStatus Status,
    DateTime CreatedAt,
    string? CurrentAssigneeName,
    DateTime? AssignedDate,
    string? QrCodeBase64,
    decimal? PurchaseCost = null,
    Guid? VendorId = null,
    Guid? LocationId = null,
    Guid? DepartmentId = null,
    string? Barcode = null,
    int? UsefulLifeMonths = null,
    DateTime? DisposedAt = null,
    string? DisposalReason = null,
    Guid? DisposedByUserId = null,
    IReadOnlyDictionary<string, string>? CustomFieldValues = null,
    string? VendorName = null,
    string? LocationName = null,
    string? DepartmentName = null,
    DateTime? DueDate = null,
    DateTime? CurrentAssignmentDueDate = null)
{
    public static AssetDto FromEntity(
        Asset asset,
        string? qrCodeBase64 = null,
        IReadOnlyDictionary<string, string>? customFieldValues = null,
        string? vendorName = null,
        string? locationName = null,
        string? departmentName = null)
    {
        var activeAssignment = asset.Assignments
            .FirstOrDefault(a => a.ReturnedDate is null);

        return new AssetDto(
            asset.Id,
            asset.AssetTag,
            asset.Name,
            asset.Category,
            asset.SerialNumber,
            asset.PurchaseDate,
            asset.WarrantyExpiryDate,
            asset.Status,
            asset.CreatedAt,
            activeAssignment?.AssignedToUser.FullName,
            activeAssignment?.AssignedDate,
            qrCodeBase64,
            asset.PurchaseCost,
            asset.VendorId,
            asset.LocationId,
            asset.DepartmentId,
            asset.Barcode,
            asset.UsefulLifeMonths,
            asset.DisposedAt,
            asset.DisposalReason,
            asset.DisposedByUserId,
            customFieldValues,
            vendorName,
            locationName,
            departmentName,
            activeAssignment?.DueDate,
            activeAssignment?.DueDate);
    }

    /// <summary>Maps stored values to their definition keys, omitting unknown definitions.</summary>
    public static async Task<IReadOnlyDictionary<string, string>> ReadCustomValuesAsync(
        ICustomFieldRepository customFields,
        Guid assetId,
        CancellationToken cancellationToken = default)
    {
        var values = await customFields.GetValuesAsync(assetId, cancellationToken);
        if (values.Count == 0)
        {
            return new Dictionary<string, string>();
        }

        var definitions = await customFields.GetAllAsync(cancellationToken);
        var keys = definitions.ToDictionary(d => d.Id, d => d.Key);

        return values
            .Where(v => v.Value is not null && keys.ContainsKey(v.DefinitionId))
            .ToDictionary(v => keys[v.DefinitionId], v => v.Value!);
    }
}
