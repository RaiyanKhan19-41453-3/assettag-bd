using System.Security.Cryptography;
using AssetTagBD.Application.Common.Interfaces;
using AssetTagBD.Application.Common.Models;
using AssetTagBD.Application.DTOs.Auth;
using AssetTagBD.Application.DTOs.Users;
using AssetTagBD.Application.Features.Platform;
using AssetTagBD.Domain.Entities;
using AssetTagBD.Domain.Enums;
using FluentValidation;
using MediatR;

namespace AssetTagBD.Application.Features.Auth;

/// <summary>
/// Completes an external OIDC sign-in. The provider/subject pair identifies the
/// account; an asserted email is only used to create a new account when the
/// provider explicitly reported email_verified.
/// </summary>
public sealed record SsoSignInCommand(
    string Provider,
    string Subject,
    string? Email,
    string? FullName,
    bool EmailVerified,
    bool AutoProvision,
    Guid? TenantId) : IRequest<Result<AuthResponseDto>>;

public sealed class SsoSignInCommandValidator : AbstractValidator<SsoSignInCommand>
{
    public SsoSignInCommandValidator()
    {
        RuleFor(x => x.Provider).NotEmpty();
        RuleFor(x => x.Subject).NotEmpty();
        RuleFor(x => x.Email).EmailAddress().When(x => !string.IsNullOrWhiteSpace(x.Email));
        RuleFor(x => x.FullName).MaximumLength(150).When(x => x.FullName is not null);
    }
}

public sealed class SsoSignInCommandHandler : IRequestHandler<SsoSignInCommand, Result<AuthResponseDto>>
{
    private const string ProviderName = "oidc";

    private readonly ISsoUserLookup _ssoUsers;
    private readonly IUserRepository _users;
    private readonly ITenantRepository _tenants;
    private readonly IJwtTokenGenerator _tokenGenerator;
    private readonly IRefreshTokenService _refreshTokens;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IServiceProvider _services;

    public SsoSignInCommandHandler(
        ISsoUserLookup ssoUsers,
        IUserRepository users,
        ITenantRepository tenants,
        IJwtTokenGenerator tokenGenerator,
        IRefreshTokenService refreshTokens,
        IPasswordHasher passwordHasher,
        IUnitOfWork unitOfWork,
        IServiceProvider services)
    {
        _ssoUsers = ssoUsers;
        _users = users;
        _tenants = tenants;
        _tokenGenerator = tokenGenerator;
        _refreshTokens = refreshTokens;
        _passwordHasher = passwordHasher;
        _unitOfWork = unitOfWork;
        _services = services;
    }

    public async Task<Result<AuthResponseDto>> Handle(
        SsoSignInCommand request,
        CancellationToken cancellationToken)
    {
        if (!string.Equals(request.Provider, ProviderName, StringComparison.OrdinalIgnoreCase))
        {
            return Result.Failure<AuthResponseDto>(
                AppErrors.BadRequest($"SSO provider '{request.Provider}' is not supported."));
        }

        if (string.IsNullOrWhiteSpace(request.Subject))
        {
            return Result.Failure<AuthResponseDto>(
                AppErrors.Unauthorized("The identity provider did not return a subject."));
        }

        var user = await _ssoUsers.FindByProviderSubjectAsync(
            ProviderName, request.Subject.Trim(), cancellationToken);

        if (user is null)
        {
            if (!request.AutoProvision)
            {
                return Result.Failure<AuthResponseDto>(AppErrors.Unauthorized(
                    "No account is linked to this SSO identity. Ask your administrator to invite you."));
            }

            if (!request.TenantId.HasValue)
            {
                return Result.Failure<AuthResponseDto>(AppErrors.BadRequest(
                    "A tenant is required for SSO account creation."));
            }

            var tenant = await _tenants.GetByIdAsync(request.TenantId.Value, cancellationToken);
            if (tenant is null || !tenant.IsActive)
            {
                return Result.Failure<AuthResponseDto>(AppErrors.BadRequest(
                    "The tenant for this SSO sign-in is unknown or inactive."));
            }

            // Never create an account from an unverified email claim: an
            // identity could otherwise claim somebody else's address.
            if (!request.EmailVerified || string.IsNullOrWhiteSpace(request.Email))
            {
                return Result.Failure<AuthResponseDto>(AppErrors.Unauthorized(
                    "A verified email address is required for SSO account creation."));
            }

            var email = request.Email.Trim().ToLowerInvariant();
            if (await _users.EmailExistsGloballyAsync(email, cancellationToken))
            {
                return Result.Failure<AuthResponseDto>(AppErrors.Conflict(
                    "An account with this email already exists. Sign in with your password to link it."));
            }

            var (maxUsers, _) = await PlanLimits.ResolveAsync(_services, cancellationToken);

            // Serialize SSO provisioning quota per tenant.
            var transaction = await _unitOfWork.BeginTransactionAsync(cancellationToken);
            try
            {
                await _unitOfWork.AcquireAdvisoryLockAsync($"tenant:{tenant.Id}:max-users", cancellationToken);

                if (await _users.EmailExistsGloballyAsync(email, cancellationToken))
                {
                    return Result.Failure<AuthResponseDto>(AppErrors.Conflict(
                        "An account with this email already exists. Sign in with your password to link it."));
                }

                var activeUsers = (await _users.GetAllAsync(cancellationToken)).Count(x => x.IsActive);
                if (activeUsers >= maxUsers)
                {
                    return Result.Failure<AuthResponseDto>(AppErrors.Conflict(
                        $"SSO provisioning would exceed the plan limit of {maxUsers} active users."));
                }

                // SSO users have no local password; store an unguessable hash so
                // password login can never succeed for them.
                var unusedPassword = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
                user = new User
                {
                    FullName = string.IsNullOrWhiteSpace(request.FullName) ? email : request.FullName.Trim(),
                    Email = email,
                    PasswordHash = _passwordHasher.Hash(unusedPassword),
                    Role = UserRole.Employee,
                    TenantId = tenant.Id,
                    SsoProvider = ProviderName,
                    SsoSubject = request.Subject.Trim()
                };

                await _users.AddAsync(user, cancellationToken);
                await _unitOfWork.SaveChangesAsync(cancellationToken);
                if (transaction.IsOwner) await transaction.CommitAsync(cancellationToken);
            }
            finally
            {
                await transaction.DisposeAsync();
            }
        }
        else
        {
            // Re-read with the tenant loaded so deactivation takes effect
            // immediately. The linked subject, not the asserted email, is proof.
            var linked = await _users.GetByIdForAuthAsync(user.Id, cancellationToken);
            if (linked is null || linked.Tenant is null || !linked.Tenant.IsActive || !linked.IsActive)
            {
                return Result.Failure<AuthResponseDto>(AppErrors.Unauthorized(
                    "This SSO account is no longer active."));
            }

            user = linked;
        }

        var (token, expiresAt) = _tokenGenerator.GenerateToken(user);
        var refreshToken = await _refreshTokens.IssueAsync(user, cancellationToken);

        return Result.Success(new AuthResponseDto(
            token, refreshToken, expiresAt, UserDto.FromEntity(user)));
    }
}
