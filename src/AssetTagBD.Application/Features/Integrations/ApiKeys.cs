using System.Security.Cryptography;
using System.Text;
using AssetTagBD.Application.Common.Interfaces;
using AssetTagBD.Application.Common.Models;
using AssetTagBD.Application.DTOs.Integrations;
using AssetTagBD.Domain.Entities;
using FluentValidation;
using MediatR;

namespace AssetTagBD.Application.Features.Integrations;

public sealed record IssueApiKeyCommand(
    string Name, int? ExpiresInDays = null, bool IsReadonly = false) : IRequest<Result<ApiKeyResultDto>>;

public sealed record GetApiKeysQuery() : IRequest<Result<IReadOnlyList<ApiKeyDto>>>;

public sealed record RevokeApiKeyCommand(Guid Id) : IRequest<Result<bool>>;

public sealed class IssueApiKeyCommandValidator : AbstractValidator<IssueApiKeyCommand>
{
    public IssueApiKeyCommandValidator() => RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
}

public sealed class RevokeApiKeyCommandValidator : AbstractValidator<RevokeApiKeyCommand>
{
    public RevokeApiKeyCommandValidator() => RuleFor(x => x.Id).NotEmpty();
}

internal static class SecretGenerator
{
    public static string NewBase64Url(int byteCount) =>
        Convert.ToBase64String(RandomNumberGenerator.GetBytes(byteCount))
            .TrimEnd('=').Replace('+', '-').Replace('/', '_');

    public static string Sha256(string value) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value))).ToLowerInvariant();
}

public sealed class IssueApiKeyCommandHandler
    : IRequestHandler<IssueApiKeyCommand, Result<ApiKeyResultDto>>
{
    private readonly IApiKeyRepository _keys;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserService _currentUser;

    public IssueApiKeyCommandHandler(
        IApiKeyRepository keys, IUnitOfWork unitOfWork, ICurrentUserService currentUser)
    {
        _keys = keys;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
    }

    public async Task<Result<ApiKeyResultDto>> Handle(
        IssueApiKeyCommand request, CancellationToken cancellationToken)
    {
        if (!_currentUser.UserId.HasValue || !_currentUser.TenantId.HasValue)
        {
            return Result.Failure<ApiKeyResultDto>(AppErrors.Unauthorized("Authentication is required."));
        }

        var secret = SecretGenerator.NewBase64Url(32);
        var prefix = secret[..8];
        var rawKey = $"atbd_{prefix}_{secret}";
        var key = new ApiKey
        {
            TenantId = _currentUser.TenantId.Value,
            Name = request.Name.Trim(),
            KeyHash = SecretGenerator.Sha256(rawKey),
            Prefix = prefix,
            CreatedByUserId = _currentUser.UserId.Value,
            CreatedAt = DateTime.UtcNow,
            ExpiresAt = request.ExpiresInDays.HasValue
                ? DateTime.UtcNow.AddDays(Math.Clamp(request.ExpiresInDays.Value, 1, 365))
                : null,
            IsReadonly = request.IsReadonly
        };

        await _keys.AddAsync(key, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(ApiKeyResultDto.FromEntity(key, rawKey));
    }
}

public sealed class GetApiKeysQueryHandler : IRequestHandler<GetApiKeysQuery, Result<IReadOnlyList<ApiKeyDto>>>
{
    private readonly IApiKeyRepository _keys;

    public GetApiKeysQueryHandler(IApiKeyRepository keys) => _keys = keys;

    public async Task<Result<IReadOnlyList<ApiKeyDto>>> Handle(
        GetApiKeysQuery request, CancellationToken cancellationToken)
    {
        var keys = await _keys.GetAllAsync(cancellationToken);
        return Result.Success<IReadOnlyList<ApiKeyDto>>(
            keys.OrderByDescending(x => x.CreatedAt).Select(ApiKeyDto.FromEntity).ToList());
    }
}

public sealed class RevokeApiKeyCommandHandler : IRequestHandler<RevokeApiKeyCommand, Result<bool>>
{
    private readonly IApiKeyRepository _keys;
    private readonly IUnitOfWork _unitOfWork;

    public RevokeApiKeyCommandHandler(IApiKeyRepository keys, IUnitOfWork unitOfWork)
    {
        _keys = keys;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<bool>> Handle(
        RevokeApiKeyCommand request, CancellationToken cancellationToken)
    {
        var key = await _keys.GetByIdAsync(request.Id, cancellationToken);
        if (key is null)
        {
            return Result.Failure<bool>(AppErrors.NotFound("API key", request.Id));
        }

        if (key.RevokedAt is null)
        {
            key.RevokedAt = DateTime.UtcNow;
            _keys.Update(key);
            await _unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return Result.Success(true);
    }
}
