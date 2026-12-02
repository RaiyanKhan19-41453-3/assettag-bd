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
/// Invites a user into the caller's tenant. Only a tenant SuperAdmin may call
/// this; public company creation uses <see cref="CreateTenantCommand"/>.
/// </summary>
public sealed record RegisterCommand(
    string FullName,
    string Email,
    string Password,
    UserRole Role,
    string? Department) : IRequest<Result<UserDto>>;

public sealed class RegisterCommandValidator : AbstractValidator<RegisterCommand>
{
    public RegisterCommandValidator()
    {
        RuleFor(x => x.FullName).NotEmpty().MaximumLength(150);
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(x => x.Password).NotEmpty().MinimumLength(8).Must(password => string.IsNullOrEmpty(password) || System.Text.Encoding.UTF8.GetByteCount(password) <= 72);
        RuleFor(x => x.Role).IsInEnum();
        RuleFor(x => x.Department).MaximumLength(150);
    }
}

public sealed class RegisterCommandHandler : IRequestHandler<RegisterCommand, Result<UserDto>>
{
    private readonly IUserRepository _users;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserService _currentUser;
    private readonly IServiceProvider _services;

    public RegisterCommandHandler(
        IUserRepository users,
        IPasswordHasher passwordHasher,
        IUnitOfWork unitOfWork,
        ICurrentUserService currentUser,
        IServiceProvider services)
    {
        _users = users;
        _passwordHasher = passwordHasher;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _services = services;
    }

    public async Task<Result<UserDto>> Handle(RegisterCommand request, CancellationToken cancellationToken)
    {
        if (!_currentUser.TenantId.HasValue)
        {
            return Result.Failure<UserDto>(AppErrors.Unauthorized("An active tenant is required."));
        }

        var tenantId = _currentUser.TenantId.Value;
        var (maxUsers, _) = await PlanLimits.ResolveAsync(_services, cancellationToken);
        var email = request.Email.Trim().ToLowerInvariant();

        var transaction = await _unitOfWork.BeginTransactionAsync(cancellationToken);
        try
        {
            await _unitOfWork.AcquireAdvisoryLockAsync($"tenant:{tenantId}:max-users", cancellationToken);

            var activeUsers = (await _users.GetAllAsync(cancellationToken)).Count(user => user.IsActive);
            if (activeUsers >= maxUsers)
            {
                return Result.Failure<UserDto>(AppErrors.Conflict("Plan limit reached"));
            }

            if (await _users.EmailExistsGloballyAsync(email, cancellationToken))
            {
                return Result.Failure<UserDto>(AppErrors.Conflict("An account with this email already exists."));
            }

            var user = new User
            {
                FullName = request.FullName.Trim(),
                Email = email,
                PasswordHash = _passwordHasher.Hash(request.Password),
                Role = request.Role,
                Department = string.IsNullOrWhiteSpace(request.Department) ? null : request.Department.Trim(),
                TenantId = tenantId
            };

            await _users.AddAsync(user, cancellationToken);
            await _unitOfWork.SaveChangesAsync(cancellationToken);
            if (transaction.IsOwner) await transaction.CommitAsync(cancellationToken);

            // Never hand the inviter a session belonging to the invited user.
            return Result.Success(UserDto.FromEntity(user));
        }
        finally
        {
            await transaction.DisposeAsync();
        }
    }
}
