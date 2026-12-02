using AssetTagBD.Application.Common.Interfaces;
using AssetTagBD.Application.Common.Models;
using AssetTagBD.Application.DTOs.Users;
using AssetTagBD.Application.Features.Platform;
using AssetTagBD.Domain.Entities;
using AssetTagBD.Domain.Enums;
using FluentValidation;
using MediatR;

namespace AssetTagBD.Application.Features.Users;

/// <summary>
/// SuperAdmin-only account lifecycle. Every security-relevant transition bumps
/// TokenVersion so access tokens issued before the change stop validating on the
/// next request (JWT validation re-reads the user).
/// </summary>
public sealed record DeactivateUserCommand(Guid Id) : IRequest<Result<UserDto>>;

public sealed record ReactivateUserCommand(Guid Id) : IRequest<Result<UserDto>>;

public sealed record ChangeUserRoleCommand(Guid Id, UserRole Role) : IRequest<Result<UserDto>>;

public sealed record SetUserDepartmentCommand(Guid Id, Guid? DepartmentId) : IRequest<Result<UserDto>>;

public sealed class DeactivateUserCommandValidator : AbstractValidator<DeactivateUserCommand>
{
    public DeactivateUserCommandValidator() => RuleFor(x => x.Id).NotEmpty();
}

public sealed class ReactivateUserCommandValidator : AbstractValidator<ReactivateUserCommand>
{
    public ReactivateUserCommandValidator() => RuleFor(x => x.Id).NotEmpty();
}

public sealed class ChangeUserRoleCommandValidator : AbstractValidator<ChangeUserRoleCommand>
{
    public ChangeUserRoleCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Role).IsInEnum();
    }
}

public sealed class SetUserDepartmentCommandValidator : AbstractValidator<SetUserDepartmentCommand>
{
    public SetUserDepartmentCommandValidator() => RuleFor(x => x.Id).NotEmpty();
}

public sealed class DeactivateUserCommandHandler : IRequestHandler<DeactivateUserCommand, Result<UserDto>>
{
    private readonly IUserRepository _users;
    private readonly ICurrentUserService _currentUser;
    private readonly IUnitOfWork _unitOfWork;

    public DeactivateUserCommandHandler(
        IUserRepository users, ICurrentUserService currentUser, IUnitOfWork unitOfWork)
    {
        _users = users;
        _currentUser = currentUser;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<UserDto>> Handle(
        DeactivateUserCommand request, CancellationToken cancellationToken)
    {
        var user = await _users.GetByIdAsync(request.Id, cancellationToken);
        if (user is null) return Result.Failure<UserDto>(AppErrors.NotFound("User", request.Id));

        if (_currentUser.UserId == user.Id)
        {
            return Result.Failure<UserDto>(AppErrors.Conflict("You cannot deactivate your own account."));
        }

        if (!user.IsActive) return Result.Success(UserDto.FromEntity(user));

        // Serialize last-admin invariant per tenant and re-check inside the lock.
        await _unitOfWork.AcquireAdvisoryLockAsync($"tenant:{user.TenantId}:superadmins", cancellationToken);
        await _unitOfWork.AcquireAdvisoryLockAsync($"tenant:{user.TenantId}:user:{user.Id}:active", cancellationToken);
        user = await _users.GetByIdAsync(request.Id, cancellationToken) ?? user;
        if (user.Role == UserRole.SuperAdmin &&
            !await UserLifecycleRules.HasOtherActiveSuperAdminAsync(
                _users, user.Id, cancellationToken))
        {
            return Result.Failure<UserDto>(AppErrors.Conflict(
                "Cannot deactivate the last active SuperAdmin."));
        }

        user.IsActive = false;
        user.DeactivatedAt = DateTime.UtcNow;
        user.TokenVersion++;
        _users.Update(user);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(UserDto.FromEntity(user));
    }
}

public sealed class ReactivateUserCommandHandler : IRequestHandler<ReactivateUserCommand, Result<UserDto>>
{
    private readonly IUserRepository _users;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IServiceProvider _services;

    public ReactivateUserCommandHandler(
        IUserRepository users, IUnitOfWork unitOfWork, IServiceProvider services)
    {
        _users = users;
        _unitOfWork = unitOfWork;
        _services = services;
    }

    public async Task<Result<UserDto>> Handle(
        ReactivateUserCommand request, CancellationToken cancellationToken)
    {
        var user = await _users.GetByIdAsync(request.Id, cancellationToken);
        if (user is null) return Result.Failure<UserDto>(AppErrors.NotFound("User", request.Id));

        if (user.IsActive) return Result.Success(UserDto.FromEntity(user));

        var (maxUsers, _) = await PlanLimits.ResolveAsync(_services, cancellationToken);
        var transaction = await _unitOfWork.BeginTransactionAsync(cancellationToken);
        try
        {
            await _unitOfWork.AcquireAdvisoryLockAsync($"tenant:{user.TenantId}:max-users", cancellationToken);

            // Re-read inside the lock; the preliminary check is not authoritative.
            user = await _users.GetByIdAsync(request.Id, cancellationToken)
                   ?? throw new InvalidOperationException("User disappeared.");
            if (user.IsActive) return Result.Success(UserDto.FromEntity(user));

            var activeUsers = (await _users.GetAllAsync(cancellationToken)).Count(x => x.IsActive);
            if (activeUsers >= maxUsers)
            {
                return Result.Failure<UserDto>(AppErrors.Conflict(
                    $"Reactivating this user would exceed the plan limit of {maxUsers} active users."));
            }

            user.IsActive = true;
            user.DeactivatedAt = null;
            user.TokenVersion++;
            _users.Update(user);
            await _unitOfWork.SaveChangesAsync(cancellationToken);
            if (transaction.IsOwner) await transaction.CommitAsync(cancellationToken);

            return Result.Success(UserDto.FromEntity(user));
        }
        finally
        {
            await transaction.DisposeAsync();
        }
    }
}

public sealed class ChangeUserRoleCommandHandler : IRequestHandler<ChangeUserRoleCommand, Result<UserDto>>
{
    private readonly IUserRepository _users;
    private readonly ICurrentUserService _currentUser;
    private readonly IUnitOfWork _unitOfWork;

    public ChangeUserRoleCommandHandler(
        IUserRepository users, ICurrentUserService currentUser, IUnitOfWork unitOfWork)
    {
        _users = users;
        _currentUser = currentUser;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<UserDto>> Handle(
        ChangeUserRoleCommand request, CancellationToken cancellationToken)
    {
        var user = await _users.GetByIdAsync(request.Id, cancellationToken);
        if (user is null) return Result.Failure<UserDto>(AppErrors.NotFound("User", request.Id));

        if (user.Role == request.Role) return Result.Success(UserDto.FromEntity(user));

        // Lower enum values are more privileged (SuperAdmin = 1).
        if (_currentUser.UserId == user.Id && (int)request.Role > (int)user.Role)
        {
            return Result.Failure<UserDto>(AppErrors.Conflict("You cannot demote yourself."));
        }

        if (user.Role == UserRole.SuperAdmin && user.IsActive)
        {
            await _unitOfWork.AcquireAdvisoryLockAsync($"tenant:{user.TenantId}:superadmins", cancellationToken);
            user = await _users.GetByIdAsync(request.Id, cancellationToken) ?? user;
            if (user.Role == UserRole.SuperAdmin && user.IsActive &&
                !await UserLifecycleRules.HasOtherActiveSuperAdminAsync(
                    _users, user.Id, cancellationToken))
            {
                return Result.Failure<UserDto>(AppErrors.Conflict(
                    "Cannot demote the last active SuperAdmin."));
            }
        }

        user.Role = request.Role;
        user.TokenVersion++;
        _users.Update(user);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(UserDto.FromEntity(user));
    }
}

public sealed class SetUserDepartmentCommandHandler
    : IRequestHandler<SetUserDepartmentCommand, Result<UserDto>>
{
    private readonly IUserRepository _users;
    private readonly IDepartmentRepository _departments;
    private readonly IUnitOfWork _unitOfWork;

    public SetUserDepartmentCommandHandler(
        IUserRepository users, IDepartmentRepository departments, IUnitOfWork unitOfWork)
    {
        _users = users;
        _departments = departments;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<UserDto>> Handle(
        SetUserDepartmentCommand request, CancellationToken cancellationToken)
    {
        var user = await _users.GetByIdAsync(request.Id, cancellationToken);
        if (user is null) return Result.Failure<UserDto>(AppErrors.NotFound("User", request.Id));

        if (request.DepartmentId.HasValue &&
            await _departments.GetByIdAsync(request.DepartmentId.Value, cancellationToken) is null)
        {
            return Result.Failure<UserDto>(
                AppErrors.NotFound("Department", request.DepartmentId.Value));
        }

        if (user.DepartmentId == request.DepartmentId) return Result.Success(UserDto.FromEntity(user));

        user.DepartmentId = request.DepartmentId;
        _users.Update(user);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(UserDto.FromEntity(user));
    }
}

internal static class UserLifecycleRules
{
    /// <summary>Tenant-filtered: the repository query only sees the caller's tenant.</summary>
    internal static async Task<bool> HasOtherActiveSuperAdminAsync(
        IUserRepository users, Guid exceptUserId, CancellationToken cancellationToken)
    {
        var usersInTenant = await users.GetAllAsync(cancellationToken);
        return usersInTenant.Any(u => u.Id != exceptUserId &&
            u.IsActive && u.Role == UserRole.SuperAdmin);
    }
}
