using AssetTagBD.Application.Common.Interfaces;
using AssetTagBD.Application.Common.Models;
using AssetTagBD.Application.DTOs.Dashboard;
using MediatR;

namespace AssetTagBD.Application.Features.Dashboard;

public sealed record GetAlertsQuery() : IRequest<Result<IReadOnlyList<DashboardAlertDto>>>;

public sealed class GetAlertsQueryHandler
    : IRequestHandler<GetAlertsQuery, Result<IReadOnlyList<DashboardAlertDto>>>
{
    private readonly IAssetExpansionRepository _assets;

    public GetAlertsQueryHandler(IAssetExpansionRepository assets) => _assets = assets;

    public async Task<Result<IReadOnlyList<DashboardAlertDto>>> Handle(
        GetAlertsQuery request, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var alerts = new List<DashboardAlertDto>();

        var warranties = await _assets.GetExpiringWarrantiesAsync(now, now.AddDays(30), cancellationToken);
        alerts.AddRange(warranties.Select(asset => new DashboardAlertDto(
            $"warranty-{asset.Id}",
            "WarrantyExpiry",
            $"Warranty expiring: {asset.AssetTag}",
            $"The warranty for {asset.Name} expires on {asset.WarrantyExpiryDate:yyyy-MM-dd}.",
            "Warning",
            asset.Id,
            asset.WarrantyExpiryDate,
            now)));

        var assignments = await _assets.GetDueAssignmentsAsync(now, cancellationToken);
        alerts.AddRange(assignments.Select(assignment => new DashboardAlertDto(
            $"assignment-{assignment.Id}",
            "AssignmentDue",
            $"Assignment due: {assignment.Asset.AssetTag}",
            $"{assignment.AssignedToUser.FullName} must return the asset by {assignment.DueDate:yyyy-MM-dd}.",
            "Warning",
            assignment.AssetId,
            assignment.DueDate,
            now)));

        var maintenance = await _assets.GetDueMaintenanceAsync(now, cancellationToken);
        alerts.AddRange(maintenance.Select(log => new DashboardAlertDto(
            $"maintenance-{log.Id}",
            "MaintenanceDue",
            $"Maintenance overdue: {log.Asset.AssetTag}",
            log.IssueDescription,
            "Critical",
            log.AssetId,
            log.DueDate,
            now)));

        return Result.Success<IReadOnlyList<DashboardAlertDto>>(alerts);
    }
}
