using AssetTagBD.Application.Common.Interfaces;
using AssetTagBD.Application.Common.Models;
using AssetTagBD.Application.DTOs.Dashboard;
using FluentValidation;
using MediatR;

namespace AssetTagBD.Application.Features.Dashboard;

/// <summary>Per-month activity counts for the last <c>Months</c> calendar months.</summary>
public sealed record GetDashboardTrendsQuery(int Months = 6)
    : IRequest<Result<IReadOnlyList<DashboardTrendDto>>>;

public sealed class GetDashboardTrendsQueryValidator : AbstractValidator<GetDashboardTrendsQuery>
{
    public GetDashboardTrendsQueryValidator() =>
        RuleFor(x => x.Months).InclusiveBetween(1, 24);
}

public sealed class GetDashboardTrendsQueryHandler
    : IRequestHandler<GetDashboardTrendsQuery, Result<IReadOnlyList<DashboardTrendDto>>>
{
    private readonly IAssetExpansionRepository _assets;
    private readonly IAssignmentRepository _assignments;
    private readonly IMaintenanceLogRepository _maintenanceLogs;
    private readonly ICurrentUserService _currentUser;

    public GetDashboardTrendsQueryHandler(
        IAssetExpansionRepository assets,
        IAssignmentRepository assignments,
        IMaintenanceLogRepository maintenanceLogs,
        ICurrentUserService currentUser)
    {
        _assets = assets;
        _assignments = assignments;
        _maintenanceLogs = maintenanceLogs;
        _currentUser = currentUser;
    }

    public async Task<Result<IReadOnlyList<DashboardTrendDto>>> Handle(
        GetDashboardTrendsQuery request, CancellationToken cancellationToken)
    {
        if (!_currentUser.TenantId.HasValue)
        {
            return Result.Failure<IReadOnlyList<DashboardTrendDto>>(
                AppErrors.Unauthorized("Authentication is required."));
        }

        var tenantId = _currentUser.TenantId.Value;
        var now = DateTime.UtcNow;
        var end = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc).AddMonths(1);
        var start = end.AddMonths(-Math.Max(1, request.Months));

        // Repositories apply the tenant query filter; the explicit TenantId
        // predicates keep cross-tenant rows out even if a filter is bypassed.
        var created = (await _assets.GetAllAsync(cancellationToken))
            .Where(x => x.TenantId == tenantId && x.CreatedAt >= start && x.CreatedAt < end)
            .GroupBy(x => x.CreatedAt.ToString("yyyy-MM"))
            .ToDictionary(x => x.Key, x => x.Count());

        var assigned = (await _assignments.GetAllAsync(cancellationToken))
            .Where(x => x.TenantId == tenantId && x.AssignedDate >= start && x.AssignedDate < end)
            .GroupBy(x => x.AssignedDate.ToString("yyyy-MM"))
            .ToDictionary(x => x.Key, x => x.Count());

        var tickets = (await _maintenanceLogs.GetAllAsync(cancellationToken))
            .Where(x => x.TenantId == tenantId && x.CreatedAt >= start && x.CreatedAt < end)
            .GroupBy(x => x.CreatedAt.ToString("yyyy-MM"))
            .ToDictionary(x => x.Key, x => x.Count());

        var result = new List<DashboardTrendDto>(request.Months);
        for (var month = start; month < end; month = month.AddMonths(1))
        {
            var key = month.ToString("yyyy-MM");
            result.Add(new DashboardTrendDto(
                key,
                created.GetValueOrDefault(key),
                assigned.GetValueOrDefault(key),
                tickets.GetValueOrDefault(key)));
        }

        return Result.Success<IReadOnlyList<DashboardTrendDto>>(result);
    }
}
