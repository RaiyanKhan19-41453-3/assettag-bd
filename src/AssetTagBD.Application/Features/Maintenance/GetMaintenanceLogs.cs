using AssetTagBD.Application.Common.Interfaces;
using AssetTagBD.Application.Common.Models;
using AssetTagBD.Application.DTOs.Maintenance;
using FluentValidation;
using MediatR;

namespace AssetTagBD.Application.Features.Maintenance;

public sealed record GetMaintenanceLogsQuery(
    Guid AssetId,
    int PageNumber = 1,
    int PageSize = 100) : IRequest<Result<IReadOnlyList<MaintenanceLogDto>>>;

public sealed record GetMaintenanceLogsPagedQuery(
    Guid AssetId,
    int PageNumber = 1,
    int PageSize = 20) : IRequest<Result<PagedResult<MaintenanceLogDto>>>;

public sealed class GetMaintenanceLogsQueryValidator : AbstractValidator<GetMaintenanceLogsQuery>
{
    public GetMaintenanceLogsQueryValidator()
    {
        RuleFor(x => x.AssetId).NotEmpty();
        RuleFor(x => x.PageNumber).InclusiveBetween(1, 100_000);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
    }
}

public sealed class GetMaintenanceLogsPagedQueryValidator
    : AbstractValidator<GetMaintenanceLogsPagedQuery>
{
    public GetMaintenanceLogsPagedQueryValidator()
    {
        RuleFor(x => x.AssetId).NotEmpty();
        RuleFor(x => x.PageNumber).InclusiveBetween(1, 100_000);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
    }
}

public sealed class GetMaintenanceLogsQueryHandler
    : IRequestHandler<GetMaintenanceLogsQuery, Result<IReadOnlyList<MaintenanceLogDto>>>
{
    private readonly IMaintenanceLogRepository _maintenanceLogs;

    public GetMaintenanceLogsQueryHandler(IMaintenanceLogRepository maintenanceLogs) =>
        _maintenanceLogs = maintenanceLogs;

    public async Task<Result<IReadOnlyList<MaintenanceLogDto>>> Handle(
        GetMaintenanceLogsQuery request, CancellationToken cancellationToken)
    {
        var logs = await _maintenanceLogs.GetByAssetIdAsync(request.AssetId, cancellationToken);

        var dtos = logs
            .OrderByDescending(m => m.CreatedAt)
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(MaintenanceLogDto.FromEntity)
            .ToList();

        return Result.Success<IReadOnlyList<MaintenanceLogDto>>(dtos);
    }
}

public sealed class GetMaintenanceLogsPagedQueryHandler
    : IRequestHandler<GetMaintenanceLogsPagedQuery, Result<PagedResult<MaintenanceLogDto>>>
{
    private readonly IMaintenanceLogRepository _maintenanceLogs;

    public GetMaintenanceLogsPagedQueryHandler(IMaintenanceLogRepository maintenanceLogs) =>
        _maintenanceLogs = maintenanceLogs;

    public async Task<Result<PagedResult<MaintenanceLogDto>>> Handle(
        GetMaintenanceLogsPagedQuery request, CancellationToken cancellationToken)
    {
        var logs = await _maintenanceLogs.GetByAssetIdAsync(request.AssetId, cancellationToken);
        var ordered = logs.OrderByDescending(m => m.CreatedAt).ToList();
        var dtos = ordered
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(MaintenanceLogDto.FromEntity)
            .ToList();

        return Result.Success(PagedResult<MaintenanceLogDto>.Create(
            dtos, request.PageNumber, request.PageSize, ordered.Count));
    }
}
