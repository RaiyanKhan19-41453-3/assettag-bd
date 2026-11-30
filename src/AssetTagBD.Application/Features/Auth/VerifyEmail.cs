using System.Collections.Concurrent;
using System.Security.Cryptography;
using AssetTagBD.Application.Common.Interfaces;
using AssetTagBD.Application.Common.Models;
using AssetTagBD.Domain.Entities;
using FluentValidation;
using MediatR;

namespace AssetTagBD.Application.Features.Auth;

/// <summary>
/// Lightweight, schema-free email verification. Tokens live in the existing
/// PasswordResetToken table with a distinct "verify_" prefix; a successful
/// confirmation sets <c>User.EmailVerified</c> and is recorded as an audit entry
/// with Action "VerifyEmail".
/// Disabled unless Auth:EmailVerificationEnabled=true.
/// </summary>
public sealed record SendVerifyEmailCommand(string Email) : IRequest<Result<bool>>;

public sealed class SendVerifyEmailCommandValidator : AbstractValidator<SendVerifyEmailCommand>
{
    public SendVerifyEmailCommandValidator() =>
        RuleFor(x => x.Email).NotEmpty().EmailAddress();
}

public sealed class SendVerifyEmailCommandHandler : IRequestHandler<SendVerifyEmailCommand, Result<bool>>
{
    private const int TokenLifetimeHours = 1;
    private const string TokenPrefix = "verify_";
    private const int MaxRequestsPerHour = 5;

    private static readonly ConcurrentDictionary<string, (int Count, DateTime WindowStart)> Requests = new();

    private readonly IUserRepository _users;
    private readonly IPasswordResetRepository _tokens;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IEmailSender _emailSender;
    private readonly IAuthSettings _settings;

    public SendVerifyEmailCommandHandler(
        IUserRepository users,
        IPasswordResetRepository tokens,
        IUnitOfWork unitOfWork,
        IEmailSender emailSender,
        IAuthSettings settings)
    {
        _users = users;
        _tokens = tokens;
        _unitOfWork = unitOfWork;
        _emailSender = emailSender;
        _settings = settings;
    }

    public async Task<Result<bool>> Handle(
        SendVerifyEmailCommand request,
        CancellationToken cancellationToken)
    {
        // In-process guard driven by configuration: no config, no tokens at all.
        if (!_settings.EmailVerificationEnabled)
        {
            return Result.Failure<bool>(AppErrors.BadRequest("Email verification is disabled."));
        }

        var email = request.Email.Trim().ToLowerInvariant();
        var user = await _users.GetByEmailForAuthAsync(email, cancellationToken);

        // Same generic result for unknown addresses so the endpoint cannot be
        // used to enumerate accounts.
        if (user is null || IsRateLimited(email))
        {
            return Result.Success(true);
        }

        var rawToken = TokenPrefix + Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

        await using var transaction = await _unitOfWork.BeginTransactionAsync(cancellationToken);

        await _tokens.RevokeUnusedForUserAsync(user.Id, "Verify", DateTime.UtcNow, cancellationToken);
        await _tokens.AddAsync(new PasswordResetToken
        {
            TokenType = "Verify",
            UserId = user.Id,
            TokenHash = ForgotPasswordCommandHandler.Hash(rawToken),
            ExpiresAt = DateTime.UtcNow.AddHours(TokenLifetimeHours),
            TenantId = user.TenantId
        }, cancellationToken);

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        var subject = "Verify your AssetTag BD email";
        var body =
            "<p>Please verify your AssetTag BD email address.</p>" +
            $"<p>Verification token: <strong>{rawToken}</strong></p>" +
            "<p>This single-use token expires in one hour. If you did not request it, ignore this email.</p>";
        await _emailSender.SendAsync(user.Email, subject, body, cancellationToken);

        if (transaction.IsOwner) await transaction.CommitAsync(cancellationToken);
        return Result.Success(true);
    }

    private static bool IsRateLimited(string email)
    {
        var now = DateTime.UtcNow;
        if (Requests.Count > 1000)
        {
            foreach (var key in Requests.Keys)
            {
                if (Requests.TryGetValue(key, out var old) && now - old.WindowStart > TimeSpan.FromHours(2))
                {
                    Requests.TryRemove(key, out _);
                }
            }
        }

        var entry = Requests.AddOrUpdate(
            email,
            _ => (1, now),
            (_, previous) => now - previous.WindowStart > TimeSpan.FromHours(1)
                ? (1, now)
                : (previous.Count + 1, previous.WindowStart));

        return entry.Count > MaxRequestsPerHour;
    }
}

/// <summary>
/// Naming matters here: AuditBehavior derives its action from the command name,
/// so a successful confirmation writes exactly one audit entry with Action
/// "VerifyEmail" and no schema change is needed.
/// </summary>
public sealed record VerifyEmailCommand(string Email, string Token) : IRequest<Result<bool>>;

public sealed class VerifyEmailCommandValidator : AbstractValidator<VerifyEmailCommand>
{
    public VerifyEmailCommandValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress();
        RuleFor(x => x.Token).NotEmpty();
    }
}

public sealed class VerifyEmailCommandHandler : IRequestHandler<VerifyEmailCommand, Result<bool>>
{
    private const string TokenPrefix = "verify_";

    private readonly IPasswordResetRepository _tokens;
    private readonly IUserRepository _users;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IAuthSettings _settings;
    private readonly IAuditWriter _audit;

    public VerifyEmailCommandHandler(
        IPasswordResetRepository tokens,
        IUserRepository users,
        IUnitOfWork unitOfWork,
        IAuthSettings settings,
        IAuditWriter audit)
    {
        _tokens = tokens;
        _users = users;
        _unitOfWork = unitOfWork;
        _settings = settings;
        _audit = audit;
    }

    public async Task<Result<bool>> Handle(
        VerifyEmailCommand request,
        CancellationToken cancellationToken)
    {
        if (!_settings.EmailVerificationEnabled)
        {
            return Result.Failure<bool>(AppErrors.BadRequest("Email verification is disabled."));
        }

        // The prefix is the token type. Password-reset tokens can never match
        // because their raw value (and therefore its hash) is different.
        if (!request.Token.StartsWith(TokenPrefix, StringComparison.Ordinal))
        {
            return Result.Failure<bool>(AppErrors.BadRequest("Invalid verification token."));
        }

        var tokenHash = ForgotPasswordCommandHandler.Hash(request.Token);
        var token = await _tokens.GetByHashAndTypeAsync(tokenHash, "Verify", cancellationToken);

        if (token is null || token.UsedAt.HasValue || token.ExpiresAt <= DateTime.UtcNow)
        {
            return Result.Failure<bool>(
                AppErrors.BadRequest("This verification token is invalid or has expired."));
        }

        var user = await _users.GetByIdForAuthAsync(token.UserId, cancellationToken);
        if (user is null ||
            !string.Equals(user.Email, request.Email.Trim().ToLowerInvariant(), StringComparison.Ordinal))
        {
            return Result.Failure<bool>(AppErrors.BadRequest("This verification token is invalid."));
        }

        await using var transaction = await _unitOfWork.BeginTransactionAsync(cancellationToken);

        // Conditional UPDATE: concurrent confirmations cannot both succeed.
        var consumed = await _tokens.TryConsumeAsync(tokenHash, "Verify", DateTime.UtcNow, cancellationToken);
        if (!consumed)
        {
            return Result.Failure<bool>(
                AppErrors.BadRequest("This verification token is invalid or has expired."));
        }

        // The token is single-use, so this is proof of ownership of the address.
        user.EmailVerified = true;
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        await _audit.RecordAsync(new AuditRecord(
            Action: "VerifyEmail", EntityType: "Email", EntityId: user.Id,
            Details: null, TenantId: user.TenantId), cancellationToken);

        if (transaction.IsOwner) await transaction.CommitAsync(cancellationToken);
        return Result.Success(true);
    }
}
