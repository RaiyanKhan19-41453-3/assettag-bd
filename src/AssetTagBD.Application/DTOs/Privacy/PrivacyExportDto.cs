using AssetTagBD.Domain.Enums;

namespace AssetTagBD.Application.DTOs.Privacy;

/// <summary>Portable copy of a person's data. Password hashes, TOTP secrets and
/// refresh tokens are deliberately absent; audit details are already redacted
/// by the allow-list in AuditBehavior.</summary>
public sealed record PrivacyProfileDto(
    Guid Id,
    string FullName,
    string Email,
    string Role,
    bool IsActive,
    DateTime CreatedAt,
    DateTime? DeactivatedAt);

public sealed record PrivacyAssignmentDto(
    Guid Id,
    Guid AssetId,
    string AssetTag,
    string AssetName,
    DateTime AssignedDate,
    DateTime? ReturnedDate,
    string? ConditionNotes,
    DateTime? DueDate);

public sealed record PrivacyRequestDto(
    Guid Id,
    AssetCategory? Category,
    string Description,
    DateTime? NeededBy,
    string Status,
    DateTime? ReviewedAt,
    string? DecisionNotes);

public sealed record PrivacyAuditDto(
    Guid Id,
    string Action,
    string EntityType,
    Guid? EntityId,
    string? Details,
    DateTime OccurredAt);

public sealed record PrivacyFileDto(
    Guid Id,
    Guid AssetId,
    string FileName,
    string ContentType,
    long SizeBytes,
    string Kind,
    DateTime UploadedAt);

public sealed record PrivacyExportDto(
    PrivacyProfileDto Profile,
    IReadOnlyList<PrivacyAssignmentDto> Assignments,
    IReadOnlyList<PrivacyRequestDto> Requests,
    IReadOnlyList<PrivacyAuditDto> AuditEntries,
    IReadOnlyList<PrivacyFileDto> Files);
