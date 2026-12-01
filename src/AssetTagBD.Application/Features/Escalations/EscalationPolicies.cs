using AssetTagBD.Application.Common.Interfaces;
using AssetTagBD.Application.Common.Models;
using AssetTagBD.Application.DTOs.Escalations;
using AssetTagBD.Domain.Entities;
using FluentValidation;
using MediatR;

namespace AssetTagBD.Application.Features.Escalations;

/// <summary>Canonical entity types an SLA policy can watch. Shared with the
/// background worker so escalation records stay consistent across replicas.</summary>
public static class EscalationTypes
{
    public const string Maintenance = "Maintenance";
    public const string AssetRequest = "AssetRequest";

    private static readonly string[] Allowed = [Maintenance, AssetRequest];

    public static bool IsValid(string? value) =>
        value is not null && Allowed.Contains(value, StringComparer.OrdinalIgnoreCase);

    public static string Normalize(string value) =>
        Allowed.First(x => x.Equals(value, StringComparison.OrdinalIgnoreCase));
}

public sealed record GetEscalationPoliciesQuery() : IRequest<Result<IReadOnlyList<EscalationPolicyDto>>>;

public sealed record CreateEscalationPolicyCommand(
    string Name,
    string EntityType,
    int WarningHours,
    int BreachHours,
    Guid EscalateToUserId,
    bool IsActive = true) : IRequest<Result<EscalationPolicyDto>>;

public sealed record DeleteEscalationPolicyCommand(Guid Id) : IRequest<Result<bool>>;

public sealed class CreateEscalationPolicyCommandValidator
    : AbstractValidator<CreateEscalationPolicyCommand>
{
    public CreateEscalationPolicyCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.EntityType).NotEmpty().MaximumLength(50)
            .Must(EscalationTypes.IsValid)
            .WithMessage("EntityType must be Maintenance or AssetRequest.");
        RuleFor(x => x.WarningHours).InclusiveBetween(0, 8760);
        RuleFor(x => x.BreachHours).InclusiveBetween(1, 8760)
            .GreaterThan(x => x.WarningHours)
            .WithMessage("BreachHours must be greater than WarningHours.");
        RuleFor(x => x.EscalateToUserId).NotEmpty();
    }
}

public sealed class DeleteEscalationPolicyCommandValidator
    : AbstractValidator<DeleteEscalationPolicyCommand>
{
    public DeleteEscalationPolicyCommandValidator() => RuleFor(x => x.Id).NotEmpty();
}

public sealed class GetEscalationPoliciesQueryHandler
    : IRequestHandler<GetEscalationPoliciesQuery, Result<IReadOnlyList<EscalationPolicyDto>>>
{
    private readonly IEscalationPolicyRepository _policies;

    public GetEscalationPoliciesQueryHandler(IEscalationPolicyRepository policies) =>
        _policies = policies;

    public async Task<Result<IReadOnlyList<EscalationPolicyDto>>> Handle(
        GetEscalationPoliciesQuery request, CancellationToken cancellationToken)
    {
        var items = (await _policies.GetAllAsync(cancellationToken))
            .OrderBy(x => x.Name).ThenBy(x => x.Id)
            .Select(EscalationPolicyDto.FromEntity).ToList();
        return Result.Success<IReadOnlyList<EscalationPolicyDto>>(items);
    }
}

public sealed class CreateEscalationPolicyCommandHandler
    : IRequestHandler<CreateEscalationPolicyCommand, Result<EscalationPolicyDto>>
{
    private readonly IEscalationPolicyRepository _policies;
    private readonly IUserRepository _users;
    private readonly ICurrentUserService _currentUser;
    private readonly IUnitOfWork _unitOfWork;

    public CreateEscalationPolicyCommandHandler(
        IEscalationPolicyRepository policies,
        IUserRepository users,
        ICurrentUserService currentUser,
        IUnitOfWork unitOfWork)
    {
        _policies = policies;
        _users = users;
        _currentUser = currentUser;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<EscalationPolicyDto>> Handle(
        CreateEscalationPolicyCommand request, CancellationToken cancellationToken)
    {
        if (!_currentUser.TenantId.HasValue)
        {
            return Result.Failure<EscalationPolicyDto>(
                AppErrors.Unauthorized("An active tenant is required."));
        }

        if (request.BreachHours <= request.WarningHours)
        {
            return Result.Failure<EscalationPolicyDto>(AppErrors.BadRequest(
                "BreachHours must be greater than WarningHours."));
        }

        if (await _users.GetByIdAsync(request.EscalateToUserId, cancellationToken) is null)
        {
            return Result.Failure<EscalationPolicyDto>(
                AppErrors.NotFound("User", request.EscalateToUserId));
        }

        var policy = new EscalationPolicy
        {
            TenantId = _currentUser.TenantId.Value,
            Name = request.Name.Trim(),
            EntityType = EscalationTypes.Normalize(request.EntityType),
            WarningHours = request.WarningHours,
            BreachHours = request.BreachHours,
            EscalateToUserId = request.EscalateToUserId,
            IsActive = request.IsActive
        };

        await _policies.AddAsync(policy, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(EscalationPolicyDto.FromEntity(policy));
    }
}

public sealed class DeleteEscalationPolicyCommandHandler
    : IRequestHandler<DeleteEscalationPolicyCommand, Result<bool>>
{
    private readonly IEscalationPolicyRepository _policies;
    private readonly IUnitOfWork _unitOfWork;

    public DeleteEscalationPolicyCommandHandler(
        IEscalationPolicyRepository policies, IUnitOfWork unitOfWork)
    {
        _policies = policies;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<bool>> Handle(
        DeleteEscalationPolicyCommand request, CancellationToken cancellationToken)
    {
        var policy = await _policies.GetByIdAsync(request.Id, cancellationToken);
        if (policy is null)
        {
            return Result.Failure<bool>(AppErrors.NotFound("Escalation policy", request.Id));
        }

        _policies.Remove(policy);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(true);
    }
}
