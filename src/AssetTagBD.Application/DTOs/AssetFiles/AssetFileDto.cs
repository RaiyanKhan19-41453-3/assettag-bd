using AssetTagBD.Domain.Entities;

namespace AssetTagBD.Application.DTOs.AssetFiles;

public sealed record AssetFileDto(
    Guid Id,
    string FileName,
    string ContentType,
    long SizeBytes,
    string Kind,
    DateTime UploadedAt,
    Guid? AssetId = null,
    Guid? UploadedByUserId = null,
    string? Url = null)
{
    public static AssetFileDto FromEntity(AssetFile file) => new(
        file.Id, file.FileName, file.ContentType, file.SizeBytes, file.Kind, file.UploadedAt,
        file.AssetId, file.UploadedByUserId);
}

/// <summary>Stream keeps large downloads out of application memory.</summary>
public sealed record AssetFileDownloadDto(string FileName, string ContentType, Stream Content);
