using AssetTagBD.Application.Common.Interfaces;
using AssetTagBD.Application.Common.Models;
using AssetTagBD.Application.DTOs.Platform;
using AssetTagBD.Domain.Entities;
using FluentValidation;
using MediatR;

namespace AssetTagBD.Application.Features.Platform;

public sealed record GetTenantPlanQuery : IRequest<Result<TenantPlanDto>>;

public sealed record UpdateTenantPlanCommand(
    string PlanName,
    int MaxUsers,
    int MaxAssets,
    decimal MonthlyPriceBdt,
    bool IsActive) : IRequest<Result<TenantPlanDto>>;

public sealed record GetTenantBrandingQuery : IRequest<Result<TenantBrandingDto>>;

public sealed record UpdateTenantBrandingCommand(
    string CompanyName,
    string? LogoDataUrl = null,
    string PrimaryColor = "#2563eb",
    string? EmailFooterHtml = null) : IRequest<Result<TenantBrandingDto>>;

public sealed class UpdateTenantPlanCommandValidator : AbstractValidator<UpdateTenantPlanCommand>
{
    public UpdateTenantPlanCommandValidator()
    {
        RuleFor(x => x.PlanName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.MaxUsers).InclusiveBetween(1, 100_000);
        RuleFor(x => x.MaxAssets).InclusiveBetween(1, 1_000_000);
        RuleFor(x => x.MonthlyPriceBdt).GreaterThanOrEqualTo(0);
    }
}

public sealed class UpdateTenantBrandingCommandValidator : AbstractValidator<UpdateTenantBrandingCommand>
{
    public UpdateTenantBrandingCommandValidator()
    {
        RuleFor(x => x.CompanyName).MaximumLength(200);
        RuleFor(x => x.LogoDataUrl).MaximumLength(4_000_000);
        RuleFor(x => x.PrimaryColor).NotEmpty().MaximumLength(20);
        RuleFor(x => x.EmailFooterHtml).MaximumLength(4000);
    }
}

public sealed class GetTenantPlanQueryHandler : IRequestHandler<GetTenantPlanQuery, Result<TenantPlanDto>>
{
    private readonly ITenantPlanRepository _plans;

    public GetTenantPlanQueryHandler(ITenantPlanRepository plans) => _plans = plans;

    public async Task<Result<TenantPlanDto>> Handle(
        GetTenantPlanQuery request, CancellationToken cancellationToken)
    {
        var plan = await _plans.GetCurrentAsync(cancellationToken);
        return Result.Success(plan is null
            ? new TenantPlanDto(Guid.Empty, "Starter", 25, 250, 0, true)
            : ToDto(plan));
    }

    internal static TenantPlanDto ToDto(TenantPlan plan) =>
        new(plan.Id, plan.PlanName, plan.MaxUsers, plan.MaxAssets,
            plan.MonthlyPriceBdt, plan.IsActive);
}

public sealed class UpdateTenantPlanCommandHandler
    : IRequestHandler<UpdateTenantPlanCommand, Result<TenantPlanDto>>
{
    private readonly ITenantPlanRepository _plans;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserService _currentUser;

    public UpdateTenantPlanCommandHandler(
        ITenantPlanRepository plans, IUnitOfWork unitOfWork, ICurrentUserService currentUser)
    {
        _plans = plans;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
    }

    public async Task<Result<TenantPlanDto>> Handle(
        UpdateTenantPlanCommand request, CancellationToken cancellationToken)
    {
        if (!_currentUser.TenantId.HasValue)
        {
            return Result.Failure<TenantPlanDto>(
                AppErrors.Unauthorized("An active tenant is required."));
        }

        var existing = await _plans.GetCurrentAsync(cancellationToken);
        var plan = new TenantPlan
        {
            Id = existing?.Id ?? Guid.NewGuid(),
            TenantId = _currentUser.TenantId.Value,
            PlanName = request.PlanName.Trim(),
            MaxUsers = request.MaxUsers,
            MaxAssets = request.MaxAssets,
            MonthlyPriceBdt = request.MonthlyPriceBdt,
            IsActive = request.IsActive
        };

        if (existing is null) await _plans.AddAsync(plan, cancellationToken);
        else _plans.Update(plan);

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(GetTenantPlanQueryHandler.ToDto(plan));
    }
}

public sealed class GetTenantBrandingQueryHandler
    : IRequestHandler<GetTenantBrandingQuery, Result<TenantBrandingDto>>
{
    private readonly ITenantBrandingRepository _branding;

    public GetTenantBrandingQueryHandler(ITenantBrandingRepository branding) => _branding = branding;

    public async Task<Result<TenantBrandingDto>> Handle(
        GetTenantBrandingQuery request, CancellationToken cancellationToken)
    {
        var branding = await _branding.GetCurrentAsync(cancellationToken);
        return Result.Success(branding is null
            ? new TenantBrandingDto(Guid.Empty, string.Empty, null, "#2563eb", null)
            : ToDto(branding));
    }

    internal static TenantBrandingDto ToDto(TenantBranding branding) =>
        new(branding.Id, branding.CompanyName, branding.LogoDataUrl,
            branding.PrimaryColor, branding.EmailFooterHtml);
}

public sealed class UpdateTenantBrandingCommandHandler
    : IRequestHandler<UpdateTenantBrandingCommand, Result<TenantBrandingDto>>
{
    private readonly ITenantBrandingRepository _branding;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserService _currentUser;

    public UpdateTenantBrandingCommandHandler(
        ITenantBrandingRepository branding, IUnitOfWork unitOfWork, ICurrentUserService currentUser)
    {
        _branding = branding;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
    }

    public async Task<Result<TenantBrandingDto>> Handle(
        UpdateTenantBrandingCommand request, CancellationToken cancellationToken)
    {
        if (!_currentUser.TenantId.HasValue)
        {
            return Result.Failure<TenantBrandingDto>(
                AppErrors.Unauthorized("An active tenant is required."));
        }

        var existing = await _branding.GetCurrentAsync(cancellationToken);
        var branding = new TenantBranding
        {
            Id = existing?.Id ?? Guid.NewGuid(),
            TenantId = _currentUser.TenantId.Value,
            CompanyName = request.CompanyName.Trim(),
            LogoDataUrl = string.IsNullOrWhiteSpace(request.LogoDataUrl) ? null : request.LogoDataUrl,
            PrimaryColor = request.PrimaryColor.Trim(),
            EmailFooterHtml = string.IsNullOrWhiteSpace(request.EmailFooterHtml) ? null : request.EmailFooterHtml
        };

        if (existing is null) await _branding.AddAsync(branding, cancellationToken);
        else _branding.Update(branding);

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(GetTenantBrandingQueryHandler.ToDto(branding));
    }
}
