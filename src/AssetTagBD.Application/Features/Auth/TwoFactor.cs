using AssetTagBD.Application.Common.Interfaces;
using AssetTagBD.Application.Common.Models;
using AssetTagBD.Application.DTOs.Auth;
using AssetTagBD.Application.DTOs.Users;
using FluentValidation;
using MediatR;

namespace AssetTagBD.Application.Features.Auth;

public sealed record EnrollTwoFactorCommand(string? Code = null) : IRequest<Result<TwoFactorEnrollmentDto>>;

public sealed record VerifyTwoFactorCommand(string Code) : IRequest<Result<UserDto>>;

public sealed record DisableTwoFactorCommand(string Code) : IRequest<Result<UserDto>>;

public sealed class VerifyTwoFactorCommandValidator : AbstractValidator<VerifyTwoFactorCommand>
{
    public VerifyTwoFactorCommandValidator() =>
        RuleFor(x => x.Code).NotEmpty().Length(6, 6).Matches(@"^\d{6}$");
}

public sealed class DisableTwoFactorCommandValidator : AbstractValidator<DisableTwoFactorCommand>
{
    public DisableTwoFactorCommandValidator() =>
        RuleFor(x => x.Code).NotEmpty().Length(6, 6).Matches(@"^\d{6}$");
}

public sealed class EnrollTwoFactorCommandHandler
    : IRequestHandler<EnrollTwoFactorCommand, Result<TwoFactorEnrollmentDto>>
{
    private readonly IUserRepository _users;
    private readonly ITotpService _totp;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserService _currentUser;

    public EnrollTwoFactorCommandHandler(
        IUserRepository users,
        ITotpService totp,
        IUnitOfWork unitOfWork,
        ICurrentUserService currentUser)
    {
        _users = users;
        _totp = totp;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
    }

    public async Task<Result<TwoFactorEnrollmentDto>> Handle(
        EnrollTwoFactorCommand request, CancellationToken cancellationToken)
    {
        if (!_currentUser.UserId.HasValue)
        {
            return Result.Failure<TwoFactorEnrollmentDto>(
                AppErrors.Unauthorized("Authentication is required."));
        }

        var user = await _users.GetByIdAsync(_currentUser.UserId.Value, cancellationToken);
        if (user is null)
        {
            return Result.Failure<TwoFactorEnrollmentDto>(
                AppErrors.Unauthorized("The current user no longer exists."));
        }

        if (user.TwoFactorEnabled)
        {
            if (string.IsNullOrWhiteSpace(request.Code) ||
                string.IsNullOrWhiteSpace(user.TwoFactorSecret) ||
                !_totp.Verify(user.TwoFactorSecret, request.Code.Trim()))
            {
                return Result.Failure<TwoFactorEnrollmentDto>(AppErrors.BadRequest(
                    "A valid current two-factor code is required to re-enroll."));
            }
        }

        var secret = _totp.GenerateSecret();
        user.TwoFactorSecret = secret;
        _users.Update(user);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        var provisioningUri = _totp.BuildProvisioningUri(user.Email, secret);
        return Result.Success(new TwoFactorEnrollmentDto(provisioningUri, QrCodeUri: provisioningUri));
    }
}

public sealed class VerifyTwoFactorCommandHandler : IRequestHandler<VerifyTwoFactorCommand, Result<UserDto>>
{
    private readonly IUserRepository _users;
    private readonly ITotpService _totp;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserService _currentUser;

    public VerifyTwoFactorCommandHandler(
        IUserRepository users,
        ITotpService totp,
        IUnitOfWork unitOfWork,
        ICurrentUserService currentUser)
    {
        _users = users;
        _totp = totp;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
    }

    public async Task<Result<UserDto>> Handle(
        VerifyTwoFactorCommand request, CancellationToken cancellationToken)
    {
        if (!_currentUser.UserId.HasValue)
        {
            return Result.Failure<UserDto>(AppErrors.Unauthorized("Authentication is required."));
        }

        var user = await _users.GetByIdAsync(_currentUser.UserId.Value, cancellationToken);
        if (user is null)
        {
            return Result.Failure<UserDto>(AppErrors.Unauthorized("The current user no longer exists."));
        }

        if (string.IsNullOrWhiteSpace(user.TwoFactorSecret))
        {
            return Result.Failure<UserDto>(AppErrors.BadRequest("Enroll in two-factor authentication first."));
        }

        if (!_totp.Verify(user.TwoFactorSecret, request.Code))
        {
            return Result.Failure<UserDto>(AppErrors.BadRequest("Invalid verification code."));
        }

        user.TwoFactorEnabled = true;
        _users.Update(user);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(UserDto.FromEntity(user));
    }
}

public sealed class DisableTwoFactorCommandHandler : IRequestHandler<DisableTwoFactorCommand, Result<UserDto>>
{
    private readonly IUserRepository _users;
    private readonly ITotpService _totp;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserService _currentUser;

    public DisableTwoFactorCommandHandler(
        IUserRepository users,
        ITotpService totp,
        IUnitOfWork unitOfWork,
        ICurrentUserService currentUser)
    {
        _users = users;
        _totp = totp;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
    }

    public async Task<Result<UserDto>> Handle(
        DisableTwoFactorCommand request, CancellationToken cancellationToken)
    {
        if (!_currentUser.UserId.HasValue)
        {
            return Result.Failure<UserDto>(AppErrors.Unauthorized("Authentication is required."));
        }

        var user = await _users.GetByIdAsync(_currentUser.UserId.Value, cancellationToken);
        if (user is null)
        {
            return Result.Failure<UserDto>(AppErrors.Unauthorized("The current user no longer exists."));
        }

        if (string.IsNullOrWhiteSpace(user.TwoFactorSecret) || !_totp.Verify(user.TwoFactorSecret, request.Code))
        {
            return Result.Failure<UserDto>(AppErrors.BadRequest("Invalid verification code."));
        }

        user.TwoFactorEnabled = false;
        user.TwoFactorSecret = null;
        _users.Update(user);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(UserDto.FromEntity(user));
    }
}
