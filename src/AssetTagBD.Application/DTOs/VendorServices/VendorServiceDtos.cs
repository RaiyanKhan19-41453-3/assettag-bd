using AssetTagBD.Domain.Entities;

namespace AssetTagBD.Application.DTOs.VendorServices;

public sealed record WarrantyClaimDto(
    Guid Id,
    Guid AssetId,
    Guid? VendorId,
    string ClaimNumber,
    DateTime ClaimDate,
    string Description,
    string Status,
    decimal? ClaimAmount,
    string? Resolution,
    DateTime? ResolvedAt)
{
    public static WarrantyClaimDto FromEntity(WarrantyClaim claim) => new(
        claim.Id, claim.AssetId, claim.VendorId, claim.ClaimNumber, claim.ClaimDate,
        claim.Description, claim.Status, claim.ClaimAmount, claim.Resolution, claim.ResolvedAt);
}

public sealed record RepairRecordDto(
    Guid Id,
    Guid AssetId,
    Guid? VendorId,
    string Description,
    DateTime SentDate,
    DateTime? ReturnedDate,
    decimal? Cost,
    string Status)
{
    public static RepairRecordDto FromEntity(RepairRecord repair) => new(
        repair.Id, repair.AssetId, repair.VendorId, repair.Description, repair.SentDate,
        repair.ReturnedDate, repair.Cost, repair.Status);
}
