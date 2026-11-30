using AssetTagBD.Application.Common.Interfaces;
using AssetTagBD.Application.Common.Models;
using AssetTagBD.Application.DTOs.Platform;
using AssetTagBD.Domain.Entities;
using FluentValidation;
using MediatR;

namespace AssetTagBD.Application.Features.Platform;

public sealed record GetRetentionPoliciesQuery : IRequest<Result<IReadOnlyList<RetentionPolicyDto>>>;

public sealed record CreateRetentionPolicyCommand(
    string EntityType, int RetentionDays, bool IsActive = true) : IRequest<Result<RetentionPolicyDto>>;

public sealed record UpdateRetentionPolicyCommand(
    Guid Id, string? EntityType = null, int? RetentionDays = null, bool? IsActive = null)
    : IRequest<Result<RetentionPolicyDto>>;

public sealed record DeleteRetentionPolicyCommand(Guid Id) : IRequest<Result<bool>>;

/// <summary>Audit is accepted as a policy type for configuration compatibility,
/// but the worker never deletes AuditEntries: a DB trigger forbids it.</summary>
internal static class RetentionEntityTypes
{
    internal static readonly string[] Allowed =
        ["Notification", "Outbox", "WebhookDelivery", "Audit"];

    internal static bool IsAllowed(string value) => Allowed.Contains(
        value.Trim(), StringComparer.OrdinalIgnoreCase);

    internal static string Normalize(string value) => Allowed.First(
        candidate => string.Equals(candidate, value.Trim(), StringComparison.OrdinalIgnoreCase));
}

public sealed class CreateRetentionPolicyCommandValidator : AbstractValidator<CreateRetentionPolicyCommand>
{
    public CreateRetentionPolicyCommandValidator()
    {
        RuleFor(x => x.EntityType).NotEmpty().Must(RetentionEntityTypes.IsAllowed)
            .WithMessage("EntityType must be Notification, Outbox, WebhookDelivery or Audit.");
        RuleFor(x => x.RetentionDays).InclusiveBetween(1, 3650);
    }
}

public sealed class UpdateRetentionPolicyCommandValidator : AbstractValidator<UpdateRetentionPolicyCommand>
{
    public UpdateRetentionPolicyCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.EntityType).Must(value => value is null || RetentionEntityTypes.IsAllowed(value))
            .WithMessage("EntityType must be Notification, Outbox, WebhookDelivery or Audit.")
            .When(x => x.EntityType is not null);
        RuleFor(x => x.RetentionDays).InclusiveBetween(1, 3650)
            .When(x => x.RetentionDays.HasValue);
    }
}

public sealed class DeleteRetentionPolicyCommandValidator : AbstractValidator<DeleteRetentionPolicyCommand>
{
    public DeleteRetentionPolicyCommandValidator() => RuleFor(x => x.Id).NotEmpty();
}

public sealed class GetRetentionPoliciesQueryHandler
    : IRequestHandler<GetRetentionPoliciesQuery, Result<IReadOnlyList<RetentionPolicyDto>>>
{
    private readonly IRetentionPolicyRepository _policies;

    public GetRetentionPoliciesQueryHandler(IRetentionPolicyRepository policies) => _policies = policies;

    public async Task<Result<IReadOnlyList<RetentionPolicyDto>>> Handle(
        GetRetentionPoliciesQuery request, CancellationToken cancellationToken)
    {
        var policies = await _policies.GetAllAsync(cancellationToken);
        IReadOnlyList<RetentionPolicyDto> items = policies
            .OrderBy(policy => policy.EntityType)
            .Select(ToDto).ToList();
        return Result.Success(items);
    }

    internal static RetentionPolicyDto ToDto(RetentionPolicy policy) =>
        new(policy.Id, policy.EntityType, policy.RetentionDays, policy.IsActive);
}

public sealed class CreateRetentionPolicyCommandHandler
    : IRequestHandler<CreateRetentionPolicyCommand, Result<RetentionPolicyDto>>
{
    private readonly IRetentionPolicyRepository _policies;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserService _currentUser;

    public CreateRetentionPolicyCommandHandler(
        IRetentionPolicyRepository policies,
        IUnitOfWork unitOfWork,
        ICurrentUserService currentUser)
    {
        _policies = policies;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
    }

    public async Task<Result<RetentionPolicyDto>> Handle(
        CreateRetentionPolicyCommand request, CancellationToken cancellationToken)
    {
        if (!_currentUser.TenantId.HasValue)
        {
            return Result.Failure<RetentionPolicyDto>(
                AppErrors.Unauthorized("An active tenant is required."));
        }

        var entityType = RetentionEntityTypes.Normalize(request.EntityType);
        if (await _policies.GetByEntityTypeAsync(entityType, cancellationToken) is not null)
        {
            return Result.Failure<RetentionPolicyDto>(AppErrors.Conflict(
                $"A retention policy for '{entityType}' already exists."));
        }

        var policy = new RetentionPolicy
        {
            EntityType = entityType,
            RetentionDays = request.RetentionDays,
            IsActive = request.IsActive,
            TenantId = _currentUser.TenantId.Value
        };
        await _policies.AddAsync(policy, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(GetRetentionPoliciesQueryHandler.ToDto(policy));
    }
}

public sealed class UpdateRetentionPolicyCommandHandler
    : IRequestHandler<UpdateRetentionPolicyCommand, Result<RetentionPolicyDto>>
{
    private readonly IRetentionPolicyRepository _policies;
    private readonly IUnitOfWork _unitOfWork;

    public UpdateRetentionPolicyCommandHandler(
        IRetentionPolicyRepository policies, IUnitOfWork unitOfWork)
    {
        _policies = policies;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<RetentionPolicyDto>> Handle(
        UpdateRetentionPolicyCommand request, CancellationToken cancellationToken)
    {
        var policy = await _policies.GetByIdAsync(request.Id, cancellationToken);
        if (policy is null)
        {
            return Result.Failure<RetentionPolicyDto>(AppErrors.NotFound("RetentionPolicy", request.Id));
        }

        if (request.EntityType is not null)
        {
            var entityType = RetentionEntityTypes.Normalize(request.EntityType);
            var duplicate = await _policies.GetByEntityTypeAsync(entityType, cancellationToken);
            if (duplicate is not null && duplicate.Id != policy.Id)
            {
                return Result.Failure<RetentionPolicyDto>(AppErrors.Conflict(
                    $"A retention policy for '{entityType}' already exists."));
            }
            policy.EntityType = entityType;
        }
        if (request.RetentionDays.HasValue) policy.RetentionDays = request.RetentionDays.Value;
        if (request.IsActive.HasValue) policy.IsActive = request.IsActive.Value;

        _policies.Update(policy);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(GetRetentionPoliciesQueryHandler.ToDto(policy));
    }
}

public sealed class DeleteRetentionPolicyCommandHandler
    : IRequestHandler<DeleteRetentionPolicyCommand, Result<bool>>
{
    private readonly IRetentionPolicyRepository _policies;
    private readonly IUnitOfWork _unitOfWork;

    public DeleteRetentionPolicyCommandHandler(
        IRetentionPolicyRepository policies, IUnitOfWork unitOfWork)
    {
        _policies = policies;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<bool>> Handle(
        DeleteRetentionPolicyCommand request, CancellationToken cancellationToken)
    {
        var policy = await _policies.GetByIdAsync(request.Id, cancellationToken);
        if (policy is null)
        {
            return Result.Failure<bool>(AppErrors.NotFound("RetentionPolicy", request.Id));
        }

        _policies.Remove(policy);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(true);
    }
}
