using AssetTagBD.Application.Common.Models;
using MediatR;

namespace AssetTagBD.Application.Features.Auth;

/// <summary>Returns the configured provider's authorization URL when OIDC is wired up.</summary>
public sealed record StartSsoQuery(string Provider) : IRequest<Result<string>>;

public sealed record SsoCallbackQuery(string Provider, string? Code, string? State)
    : IRequest<Result<string>>;

public sealed class StartSsoQueryHandler : IRequestHandler<StartSsoQuery, Result<string>>
{
    public Task<Result<string>> Handle(StartSsoQuery request, CancellationToken cancellationToken) =>
        Task.FromResult(Result.Failure<string>(
            new Error("NotImplemented", "SSO provider not configured")));
}

public sealed class SsoCallbackQueryHandler : IRequestHandler<SsoCallbackQuery, Result<string>>
{
    public Task<Result<string>> Handle(SsoCallbackQuery request, CancellationToken cancellationToken) =>
        Task.FromResult(Result.Failure<string>(
            new Error("NotImplemented", "SSO provider not configured")));
}
