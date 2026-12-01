using AssetTagBD.Application.Common.Extensions;
using AssetTagBD.Application.Common.Interfaces;
using AssetTagBD.Application.Common.Models;
using AssetTagBD.Application.DTOs.Escalations;
using AssetTagBD.Domain.Entities;
using FluentValidation;
using MediatR;

namespace AssetTagBD.Application.Features.Escalations;

public sealed record GetDelegationsQuery() : IRequest<Result<IReadOnlyList<DelegationDto>>>;

public sealed record CreateDelegationCommand(
    Guid? FromUserId,
    Guid ToUserId,
    DateTime StartsAt,
    DateTime EndsAt,
    string? Reason = null,
    bool IsActive = true) : IRequest<Result<DelegationDto>>;

public sealed record DeleteDelegationCommand(Guid Id) : IRequest<Result<bool>>;

public sealed class CreateDelegationCommandValidator : AbstractValidator<CreateDelegationCommand>
{
    public CreateDelegationCommandValidator()
    {
        RuleFor(x => x.FromUserId).NotEmpty().When(x => x.FromUserId.HasValue);
        RuleFor(x => x.ToUserId).NotEmpty();
        RuleFor(x => x.EndsAt).GreaterThan(x => x.StartsAt)
            .WithMessage("EndsAt must be after StartsAt.");
        RuleFor(x => x.Reason).MaximumLength(500);
    }
}

public sealed class DeleteDelegationCommandValidator : AbstractValidator<DeleteDelegationCommand>
{
    public DeleteDelegationCommandValidator() => RuleFor(x => x.Id).NotEmpty();
}

public sealed class GetDelegationsQueryHandler
    : IRequestHandler<GetDelegationsQuery, Result<IReadOnlyList<DelegationDto>>>
{
    private readonly IDelegationRepository _delegations;

    public GetDelegationsQueryHandler(IDelegationRepository delegations) => _delegations = delegations;

    public async Task<Result<IReadOnlyList<DelegationDto>>> Handle(
        GetDelegationsQuery request, CancellationToken cancellationToken)
    {
        var items = (await _delegations.GetAllAsync(cancellationToken))
            .OrderByDescending(x => x.StartsAt).ThenBy(x => x.Id)
            .Select(DelegationDto.FromEntity).ToList();
        return Result.Success<IReadOnlyList<DelegationDto>>(items);
    }
}

public sealed class CreateDelegationCommandHandler
    : IRequestHandler<CreateDelegationCommand, Result<DelegationDto>>
{
    private readonly IDelegationRepository _delegations;
    private readonly IUserRepository _users;
    private readonly ICurrentUserService _currentUser;
    private readonly IUnitOfWork _unitOfWork;

    public CreateDelegationCommandHandler(
        IDelegationRepository delegations,
        IUserRepository users,
        ICurrentUserService currentUser,
        IUnitOfWork unitOfWork)
    {
        _delegations = delegations;
        _users = users;
        _currentUser = currentUser;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<DelegationDto>> Handle(
        CreateDelegationCommand request, CancellationToken cancellationToken)
    {
        if (!_currentUser.UserId.HasValue || !_currentUser.TenantId.HasValue)
        {
            return Result.Failure<DelegationDto>(AppErrors.Unauthorized("Authentication is required."));
        }

        var callerId = _currentUser.UserId.Value;
        var fromUserId = request.FromUserId ?? callerId;

        if (fromUserId != callerId &&
            !string.Equals(_currentUser.Role, "SuperAdmin", StringComparison.OrdinalIgnoreCase))
        {
            return Result.Failure<DelegationDto>(AppErrors.Unauthorized(
                "Only a SuperAdmin can delegate on behalf of another user."));
        }

        if (fromUserId == request.ToUserId)
        {
            return Result.Failure<DelegationDto>(
                AppErrors.BadRequest("A user cannot delegate to themselves."));
        }

        var fromUser = await _users.GetByIdAsync(fromUserId, cancellationToken);
        if (fromUser is null)
        {
            return Result.Failure<DelegationDto>(AppErrors.NotFound("User", fromUserId));
        }
        if (!fromUser.IsActive)
        {
            return Result.Failure<DelegationDto>(
                AppErrors.Conflict("An inactive user cannot delegate approvals."));
        }

        var toUser = await _users.GetByIdAsync(request.ToUserId, cancellationToken);
        if (toUser is null)
        {
            return Result.Failure<DelegationDto>(AppErrors.NotFound("User", request.ToUserId));
        }
        if (!toUser.IsActive)
        {
            return Result.Failure<DelegationDto>(
                AppErrors.Conflict("Delegation target must be an active user."));
        }

        var delegation = new Delegation
        {
            TenantId = _currentUser.TenantId.Value,
            FromUserId = fromUserId,
            ToUserId = request.ToUserId,
            StartsAt = request.StartsAt.AsUtc(),
            EndsAt = request.EndsAt.AsUtc(),
            Reason = string.IsNullOrWhiteSpace(request.Reason) ? null : request.Reason.Trim(),
            IsActive = request.IsActive
        };

        await _delegations.AddAsync(delegation, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(DelegationDto.FromEntity(delegation));
    }
}

public sealed class DeleteDelegationCommandHandler
    : IRequestHandler<DeleteDelegationCommand, Result<bool>>
{
    private readonly IDelegationRepository _delegations;
    private readonly ICurrentUserService _currentUser;
    private readonly IUnitOfWork _unitOfWork;

    public DeleteDelegationCommandHandler(
        IDelegationRepository delegations,
        ICurrentUserService currentUser,
        IUnitOfWork unitOfWork)
    {
        _delegations = delegations;
        _currentUser = currentUser;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<bool>> Handle(
        DeleteDelegationCommand request, CancellationToken cancellationToken)
    {
        var delegation = await _delegations.GetByIdAsync(request.Id, cancellationToken);
        if (delegation is null)
        {
            return Result.Failure<bool>(AppErrors.NotFound("Delegation", request.Id));
        }

        var isSuperAdmin = string.Equals(_currentUser.Role, "SuperAdmin", StringComparison.OrdinalIgnoreCase);
        if (!isSuperAdmin && delegation.FromUserId != _currentUser.UserId)
        {
            return Result.Failure<bool>(AppErrors.Unauthorized(
                "Only the delegation owner or a SuperAdmin can remove it."));
        }

        _delegations.Remove(delegation);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(true);
    }
}
