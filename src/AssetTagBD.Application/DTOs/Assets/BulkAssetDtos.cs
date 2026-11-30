namespace AssetTagBD.Application.DTOs.Assets;

/// <summary>Per-item outcome of a bulk operation. Errors are human-readable and
/// already include the offending asset id so callers can display them as-is.</summary>
public sealed record BulkOperationResultDto(
    int Succeeded,
    int Failed,
    IReadOnlyList<string> Errors);

/// <summary>Assets sharing a non-empty AssetTag or SerialNumber.</summary>
public sealed record DuplicateGroupDto(
    string Key,
    string Value,
    int Count,
    IReadOnlyList<Guid> AssetIds);
