using AssetTagBD.Application.Common.Interfaces;
using AssetTagBD.Application.Common.Models;
using AssetTagBD.Application.DTOs.AssetFiles;
using AssetTagBD.Domain.Entities;
using FluentValidation;
using MediatR;

namespace AssetTagBD.Application.Features.AssetFiles;

internal static class AssetFileName
{
    /// <summary>Normalize obfuscated names before checking or storing them.</summary>
    public static string Normalize(string name)
    {
        var decoded = Uri.UnescapeDataString(name);
        decoded = new string(decoded
            .Where(c => !char.IsControl(c) && c is not ('\u200B' or '\u200C' or '\u200D' or '\uFEFF'))
            .ToArray())
            .Replace('\uFF0E', '.')
            .Replace('。', '.');
        return decoded.Trim().TrimEnd('.', ' ');
    }

}

public sealed record GetAssetFilesQuery(Guid AssetId) : IRequest<Result<IReadOnlyList<AssetFileDto>>>;

public sealed record DownloadAssetFileQuery(Guid AssetId, Guid FileId)
    : IRequest<Result<AssetFileDownloadDto>>;

/// <summary>The stream is consumed once, scanned, then uploaded to MinIO.
/// There is deliberately no byte limit in the application layer.</summary>
public sealed record UploadAssetFileCommand(
    Guid AssetId,
    string FileName,
    string ContentType,
    Stream Content) : IRequest<Result<AssetFileDto>>;

public sealed record DeleteAssetFileCommand(Guid AssetId, Guid FileId) : IRequest<Result<bool>>;

public sealed class GetAssetFilesQueryValidator : AbstractValidator<GetAssetFilesQuery>
{
    public GetAssetFilesQueryValidator() => RuleFor(x => x.AssetId).NotEmpty();
}

public sealed class DownloadAssetFileQueryValidator : AbstractValidator<DownloadAssetFileQuery>
{
    public DownloadAssetFileQueryValidator()
    {
        RuleFor(x => x.AssetId).NotEmpty();
        RuleFor(x => x.FileId).NotEmpty();
    }
}

public sealed class UploadAssetFileCommandValidator : AbstractValidator<UploadAssetFileCommand>
{
    // Block executable/script/active-web payloads; everything else is allowed and scanned.
    private static readonly string[] DangerousExtensions =
    [
        ".exe", ".dll", ".sh", ".bat", ".cmd", ".ps1", ".js", ".vbs",
        ".php", ".php5", ".phtml", ".asp", ".aspx", ".jsp", ".py", ".rb",
        ".msi", ".scr", ".com", ".jar", ".war",
        ".html", ".htm", ".xhtml", ".mhtml", ".svg", ".swf"
    ];

    public UploadAssetFileCommandValidator()
    {
        RuleFor(x => x.AssetId).NotEmpty();
        RuleFor(x => x.FileName).NotEmpty().MaximumLength(256)
            .Must(name => AssetFileName.Normalize(name).Split('.').Skip(1).All(segment =>
                !DangerousExtensions.Contains("." + segment.ToLowerInvariant(), StringComparer.OrdinalIgnoreCase)))
            .WithMessage("Executable and script files are not allowed.");
        RuleFor(x => x.ContentType).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Content).NotNull()
            .Must(stream => stream.CanRead && stream.CanSeek)
            .WithMessage("A readable, seekable file stream is required.");
    }
}

public sealed class DeleteAssetFileCommandValidator : AbstractValidator<DeleteAssetFileCommand>
{
    public DeleteAssetFileCommandValidator()
    {
        RuleFor(x => x.AssetId).NotEmpty();
        RuleFor(x => x.FileId).NotEmpty();
    }
}

public sealed class GetAssetFilesQueryHandler
    : IRequestHandler<GetAssetFilesQuery, Result<IReadOnlyList<AssetFileDto>>>
{
    private readonly IAssetRepository _assets;
    private readonly IAssetFileRepository _files;
    private readonly IObjectStorage _storage;
    private readonly ICurrentUserService _currentUser;
    private readonly IAssignmentRepository _assignments;

    public GetAssetFilesQueryHandler(
        IAssetRepository assets,
        IAssetFileRepository files,
        IObjectStorage storage,
        ICurrentUserService currentUser,
        IAssignmentRepository assignments)
    {
        _assets = assets;
        _files = files;
        _storage = storage;
        _currentUser = currentUser;
        _assignments = assignments;
    }

    public async Task<Result<IReadOnlyList<AssetFileDto>>> Handle(
        GetAssetFilesQuery request, CancellationToken cancellationToken)
    {
        if (await _assets.GetByIdAsync(request.AssetId, cancellationToken) is null)
        {
            return Result.Failure<IReadOnlyList<AssetFileDto>>(
                AppErrors.NotFound("Asset", request.AssetId));
        }

        if (!await CanAccessAssetFilesAsync(request.AssetId, cancellationToken))
        {
            return Result.Failure<IReadOnlyList<AssetFileDto>>(
                AppErrors.Unauthorized("You do not have access to this asset's files."));
        }

        var files = await _files.GetForAssetAsync(request.AssetId, cancellationToken);
        var items = files.Select(file => AssetFileDto.FromEntity(file) with
        {
            Url = string.IsNullOrWhiteSpace(file.ObjectKey)
                ? null
                : _storage.GetPresignedUrl(file.ObjectKey, TimeSpan.FromMinutes(10))
        }).ToList();
        return Result.Success<IReadOnlyList<AssetFileDto>>(items);
    }

    internal static bool IsPrivilegedFileReader(string? role) =>
        string.Equals(role, "SuperAdmin", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(role, "ITManager", StringComparison.OrdinalIgnoreCase);

    internal static async Task<bool> CanAccessAsync(
        ICurrentUserService currentUser,
        IAssignmentRepository assignments,
        Guid assetId,
        CancellationToken cancellationToken)
    {
        if (IsPrivilegedFileReader(currentUser.Role)) return true;
        if (!_currentUserHasId(currentUser) || !string.Equals(currentUser.Role, "Employee", StringComparison.OrdinalIgnoreCase))
            return false;

        var active = await assignments.GetActiveByAssetIdAsync(assetId, cancellationToken);
        return active is not null && active.AssignedToUserId == currentUser.UserId;
    }

    private static bool _currentUserHasId(ICurrentUserService currentUser) => currentUser.UserId.HasValue;

    private Task<bool> CanAccessAssetFilesAsync(Guid assetId, CancellationToken cancellationToken) =>
        CanAccessAsync(_currentUser, _assignments, assetId, cancellationToken);
}

public sealed class DownloadAssetFileQueryHandler
    : IRequestHandler<DownloadAssetFileQuery, Result<AssetFileDownloadDto>>
{
    private readonly IAssetRepository _assets;
    private readonly IAssetFileRepository _files;
    private readonly IObjectStorage _storage;
    private readonly ICurrentUserService _currentUser;
    private readonly IAssignmentRepository _assignments;

    public DownloadAssetFileQueryHandler(
        IAssetRepository assets,
        IAssetFileRepository files,
        IObjectStorage storage,
        ICurrentUserService currentUser,
        IAssignmentRepository assignments)
    {
        _assets = assets;
        _files = files;
        _storage = storage;
        _currentUser = currentUser;
        _assignments = assignments;
    }

    public async Task<Result<AssetFileDownloadDto>> Handle(
        DownloadAssetFileQuery request, CancellationToken cancellationToken)
    {
        if (await _assets.GetByIdAsync(request.AssetId, cancellationToken) is null)
        {
            return Result.Failure<AssetFileDownloadDto>(AppErrors.NotFound("Asset", request.AssetId));
        }

        if (!await GetAssetFilesQueryHandler.CanAccessAsync(
                _currentUser, _assignments, request.AssetId, cancellationToken))
        {
            return Result.Failure<AssetFileDownloadDto>(
                AppErrors.Unauthorized("You do not have access to this asset's files."));
        }

        var file = await _files.GetByIdAsync(request.FileId, cancellationToken);
        if (file is null || file.AssetId != request.AssetId || string.IsNullOrWhiteSpace(file.ObjectKey))
        {
            return Result.Failure<AssetFileDownloadDto>(AppErrors.NotFound("Asset file", request.FileId));
        }

        var stream = await _storage.OpenReadAsync(file.ObjectKey, cancellationToken);
        return Result.Success(new AssetFileDownloadDto(file.FileName, file.ContentType, stream));
    }
}

public sealed class UploadAssetFileCommandHandler
    : IRequestHandler<UploadAssetFileCommand, Result<AssetFileDto>>
{
    private readonly IAssetRepository _assets;
    private readonly IAssetFileRepository _files;
    private readonly IObjectStorage _storage;
    private readonly IFileScanner _scanner;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserService _currentUser;

    public UploadAssetFileCommandHandler(
        IAssetRepository assets,
        IAssetFileRepository files,
        IObjectStorage storage,
        IFileScanner scanner,
        IUnitOfWork unitOfWork,
        ICurrentUserService currentUser)
    {
        _assets = assets;
        _files = files;
        _storage = storage;
        _scanner = scanner;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
    }

    public async Task<Result<AssetFileDto>> Handle(
        UploadAssetFileCommand request, CancellationToken cancellationToken)
    {
        if (!_currentUser.UserId.HasValue)
        {
            return Result.Failure<AssetFileDto>(AppErrors.Unauthorized("Authentication is required."));
        }

        var asset = await _assets.GetByIdAsync(request.AssetId, cancellationToken);
        if (asset is null)
        {
            return Result.Failure<AssetFileDto>(AppErrors.NotFound("Asset", request.AssetId));
        }

        try
        {
            if (!await _scanner.IsCleanAsync(request.Content, cancellationToken))
            {
                return Result.Failure<AssetFileDto>(AppErrors.BadRequest(
                    "The file was rejected by the virus scanner."));
            }
        }
        catch (Exception)
        {
            return Result.Failure<AssetFileDto>(AppErrors.Conflict(
                "The file scanner is temporarily unavailable. Please try again later."));
        }

        var normalizedName = Path.GetFileName(AssetFileName.Normalize(request.FileName));
        var extension = Path.GetExtension(normalizedName).ToLowerInvariant();

        var file = new AssetFile
        {
            TenantId = asset.TenantId,
            AssetId = asset.Id,
            FileName = normalizedName,
            ContentType = request.ContentType,
            SizeBytes = request.Content.CanSeek ? request.Content.Length : 0,
            ObjectKey = $"tenants/{asset.TenantId}/assets/{asset.Id}/{Guid.NewGuid():N}{extension}",
            Kind = extension is ".pdf" or ".docx" ? "Document" : "Photo",
            UploadedByUserId = _currentUser.UserId.Value,
            UploadedAt = DateTime.UtcNow
        };

        try
        {
            await _storage.PutAsync(file.ObjectKey, request.Content, request.ContentType, cancellationToken);
        }
        catch (Exception)
        {
            return Result.Failure<AssetFileDto>(AppErrors.Conflict(
                "File storage is temporarily unavailable. Please try again later."));
        }

        await _files.AddAsync(file, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(AssetFileDto.FromEntity(file) with
        {
            Url = _storage.GetPresignedUrl(file.ObjectKey, TimeSpan.FromMinutes(10))
        });
    }
}

public sealed class DeleteAssetFileCommandHandler
    : IRequestHandler<DeleteAssetFileCommand, Result<bool>>
{
    private readonly IAssetRepository _assets;
    private readonly IAssetFileRepository _files;
    private readonly IObjectStorage _storage;
    private readonly IUnitOfWork _unitOfWork;

    public DeleteAssetFileCommandHandler(
        IAssetRepository assets, IAssetFileRepository files,
        IObjectStorage storage, IUnitOfWork unitOfWork)
    {
        _assets = assets;
        _files = files;
        _storage = storage;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<bool>> Handle(
        DeleteAssetFileCommand request, CancellationToken cancellationToken)
    {
        if (await _assets.GetByIdAsync(request.AssetId, cancellationToken) is null)
        {
            return Result.Failure<bool>(AppErrors.NotFound("Asset", request.AssetId));
        }

        var file = await _files.GetByIdAsync(request.FileId, cancellationToken);
        if (file is null || file.AssetId != request.AssetId)
        {
            return Result.Failure<bool>(AppErrors.NotFound("Asset file", request.FileId));
        }

        if (!string.IsNullOrWhiteSpace(file.ObjectKey))
        {
            await _storage.DeleteAsync(file.ObjectKey, cancellationToken);
        }
        _files.Remove(file);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(true);
    }
}
