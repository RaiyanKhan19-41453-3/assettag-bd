using AssetTagBD.Domain.Enums;

namespace AssetTagBD.Application.DTOs.AssetRequests;

public sealed record AssetRequestDto(
    Guid Id,
    Guid RequestedByUserId,
    AssetCategory? Category,
    string Description,
    DateTime? NeededBy,
    AssetRequestStatus Status,
    Guid? ReviewedByUserId,
    DateTime? ReviewedAt,
    string? DecisionNotes,
    Guid? CreatedAssetId,
    bool HasSignature,
    string? RequestedByName = null,
    string? SignatureDataUrl = null,
    DateTime? CreatedAt = null);
