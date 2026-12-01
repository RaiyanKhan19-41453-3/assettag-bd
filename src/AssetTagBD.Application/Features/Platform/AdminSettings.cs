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
        RuleFor(x => x.LogoDataUrl).MaximumLength(4_000_000)
            .Must(url => string.IsNullOrWhiteSpace(url) ||
                         System.Text.RegularExpressions.Regex.IsMatch(url,
                             @"^data:image/(png|jpeg|gif|webp);base64,",
                             System.Text.RegularExpressions.RegexOptions.IgnoreCase))
            .WithMessage("LogoDataUrl must be a data:image/(png|jpeg|gif|webp);base64, URL.");
        RuleFor(x => x.PrimaryColor)
            .NotEmpty()
            .Matches("^#[0-9a-fA-F]{6}$")
            .WithMessage("PrimaryColor must be a 6-digit hex color, e.g. #2563eb.");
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
        if (existing is null)
        {
            var created = new TenantPlan
            {
                TenantId = _currentUser.TenantId.Value,
                PlanName = request.PlanName.Trim(),
                MaxUsers = request.MaxUsers,
                MaxAssets = request.MaxAssets,
                MonthlyPriceBdt = request.MonthlyPriceBdt,
                IsActive = request.IsActive
            };
            await _plans.AddAsync(created, cancellationToken);
            await _unitOfWork.SaveChangesAsync(cancellationToken);
            return Result.Success(GetTenantPlanQueryHandler.ToDto(created));
        }

        // GetCurrentAsync is no-tracking. Load the row as tracked and mutate only
        // submitted fields so concurrent changes are not clobbered by Set.Update.
        var plan = await _plans.GetByIdAsync(existing.Id, cancellationToken);
        if (plan is null)
        {
            return Result.Failure<TenantPlanDto>(AppErrors.NotFound("Tenant plan", existing.Id));
        }

        var planName = request.PlanName.Trim();
        if (plan.PlanName != planName) plan.PlanName = planName;
        if (plan.MaxUsers != request.MaxUsers) plan.MaxUsers = request.MaxUsers;
        if (plan.MaxAssets != request.MaxAssets) plan.MaxAssets = request.MaxAssets;
        if (plan.MonthlyPriceBdt != request.MonthlyPriceBdt) plan.MonthlyPriceBdt = request.MonthlyPriceBdt;
        if (plan.IsActive != request.IsActive) plan.IsActive = request.IsActive;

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
        var logo = string.IsNullOrWhiteSpace(request.LogoDataUrl) ? null : request.LogoDataUrl;
        var footer = string.IsNullOrWhiteSpace(request.EmailFooterHtml) ? null : request.EmailFooterHtml;
        var primaryColor = request.PrimaryColor.Trim();
        var companyName = request.CompanyName.Trim();

        if (existing is null)
        {
            var created = new TenantBranding
            {
                TenantId = _currentUser.TenantId.Value,
                CompanyName = companyName,
                LogoDataUrl = logo,
                PrimaryColor = primaryColor,
                EmailFooterHtml = footer
            };
            await _branding.AddAsync(created, cancellationToken);
            await _unitOfWork.SaveChangesAsync(cancellationToken);
            return Result.Success(GetTenantBrandingQueryHandler.ToDto(created));
        }

        // Load a tracked entity and change only submitted fields instead of
        // attaching a fresh entity over the row (which clobbers concurrent edits).
        var branding = await _branding.GetByIdAsync(existing.Id, cancellationToken);
        if (branding is null)
        {
            return Result.Failure<TenantBrandingDto>(AppErrors.NotFound("Tenant branding", existing.Id));
        }

        if (branding.CompanyName != companyName) branding.CompanyName = companyName;
        if (branding.LogoDataUrl != logo) branding.LogoDataUrl = logo;
        if (branding.PrimaryColor != primaryColor) branding.PrimaryColor = primaryColor;
        if (branding.EmailFooterHtml != footer) branding.EmailFooterHtml = footer;

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(GetTenantBrandingQueryHandler.ToDto(branding));
    }
}
