using AssetTagBD.Application.Common.Interfaces;
using AssetTagBD.Application.Common.Models;
using FluentValidation;
using MediatR;

namespace AssetTagBD.Application.Features.Auth;

public sealed record ResetPasswordCommand(string Email, string Token, string NewPassword)
    : IRequest<Result<bool>>;

public sealed class ResetPasswordCommandValidator : AbstractValidator<ResetPasswordCommand>
{
    public ResetPasswordCommandValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress();
        RuleFor(x => x.Token).NotEmpty();
        RuleFor(x => x.NewPassword).NotEmpty().MinimumLength(8).Must(password => string.IsNullOrEmpty(password) || System.Text.Encoding.UTF8.GetByteCount(password) <= 72);
    }
}

public sealed class ResetPasswordCommandHandler : IRequestHandler<ResetPasswordCommand, Result<bool>>
{
    private readonly IPasswordResetRepository _resetTokens;
    private readonly IUserRepository _users;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IRefreshTokenService _refreshTokens;
    private readonly IUnitOfWork _unitOfWork;

    public ResetPasswordCommandHandler(
        IPasswordResetRepository resetTokens,
        IUserRepository users,
        IPasswordHasher passwordHasher,
        IRefreshTokenService refreshTokens,
        IUnitOfWork unitOfWork)
    {
        _resetTokens = resetTokens;
        _users = users;
        _passwordHasher = passwordHasher;
        _refreshTokens = refreshTokens;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<bool>> Handle(ResetPasswordCommand request, CancellationToken cancellationToken)
    {
        // Email-verification tokens share this table with a "verify_" prefix;
        // they must never be accepted as password-reset secrets.
        if (request.Token.StartsWith("verify_", StringComparison.OrdinalIgnoreCase))
        {
            return Result.Failure<bool>(AppErrors.BadRequest("This password reset link is invalid."));
        }

        var token = await _resetTokens.GetByHashAndTypeAsync(
            ForgotPasswordCommandHandler.Hash(request.Token), "Reset", cancellationToken);

        if (token is null)
        {
            return Result.Failure<bool>(AppErrors.BadRequest("This password reset link is invalid or has expired."));
        }

        var user = await _users.GetByIdForAuthAsync(token.UserId, cancellationToken);
        if (user is null)
        {
            return Result.Failure<bool>(AppErrors.BadRequest("This password reset link is invalid."));
        }

        // The token is the real secret, but binding it to the submitted email
        // prevents a valid token from being replayed against a different address.
        if (!string.Equals(user.Email, request.Email.Trim().ToLowerInvariant(), StringComparison.Ordinal))
        {
            return Result.Failure<bool>(AppErrors.BadRequest("This password reset link is invalid."));
        }

        // One transaction: token consumption, password change and session
        // revocation must all happen together or none of them do.
        await using var transaction = await _unitOfWork.BeginTransactionAsync(cancellationToken);

        // Conditional UPDATE is the real single-use guard - two concurrent
        // requests cannot both consume the same token.
        var consumed = await _resetTokens.TryConsumeAsync(
            ForgotPasswordCommandHandler.Hash(request.Token), "Reset", DateTime.UtcNow, cancellationToken);
        if (!consumed)
        {
            return Result.Failure<bool>(AppErrors.BadRequest("This password reset link is invalid or has expired."));
        }

        // Any other outstanding reset links for this user become useless too.
        await _resetTokens.RevokeUnusedForUserAsync(user.Id, "Reset", DateTime.UtcNow, cancellationToken);

        user.PasswordHash = _passwordHasher.Hash(request.NewPassword);
        user.TokenVersion++; // invalidates every access token issued before this reset

        // Logging out every session is the safe default after a password change.
        await _refreshTokens.RevokeAllForUserAsync(user.Id, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        if (transaction.IsOwner) await transaction.CommitAsync(cancellationToken);

        return Result.Success(true);
    }
}
