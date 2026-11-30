using AssetTagBD.Domain.Enums;

namespace AssetTagBD.Application.DTOs.AuditCampaigns;

public sealed record AuditCampaignDto(
    Guid Id,
    string Name,
    AuditCampaignStatus Status,
    DateTime StartedAt,
    DateTime? CompletedAt,
    Guid CreatedByUserId,
    string? Notes,
    string? CreatedByName = null,
    int TotalItems = 0,
    int CountedItems = 0,
    int MissingItems = 0,
    DateTime? CreatedAt = null);

public sealed record AuditCampaignItemDto(
    Guid Id,
    Guid CampaignId,
    Guid AssetId,
    string? AssetTag,
    string? AssetName,
    AuditItemStatus Status,
    DateTime? CountedAt,
    Guid? CountedByUserId,
    string? CountedByName,
    string? Notes);

public sealed record AuditCampaignDetailDto(
    AuditCampaignDto Campaign,
    IReadOnlyList<AuditCampaignItemDto> Items);
