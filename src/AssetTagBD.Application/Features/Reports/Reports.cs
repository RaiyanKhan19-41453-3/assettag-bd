using AssetTagBD.Application.Common.Interfaces;
using AssetTagBD.Application.Common.Models;
using FluentValidation;
using MediatR;

namespace AssetTagBD.Application.Features.Reports;

public sealed record GetAssetsReportQuery() : IRequest<Result<ReportTable>>;

public sealed record GetAuditReportQuery() : IRequest<Result<ReportTable>>;

public sealed class GetAuditReportQueryValidator : AbstractValidator<GetAuditReportQuery>
{
    public GetAuditReportQueryValidator() { }
}

public sealed class GetAssetsReportQueryHandler : IRequestHandler<GetAssetsReportQuery, Result<ReportTable>>
{
    private readonly IAssetExpansionRepository _assets;

    public GetAssetsReportQueryHandler(IAssetExpansionRepository assets) => _assets = assets;

    public async Task<Result<ReportTable>> Handle(
        GetAssetsReportQuery request, CancellationToken cancellationToken)
    {
        var assets = await _assets.GetAllForExportAsync(cancellationToken);
        var rows = assets.Select(asset => (IReadOnlyList<string>)new[]
        {
            asset.AssetTag,
            asset.Name,
            asset.Category.ToString(),
            asset.Status.ToString(),
            asset.SerialNumber ?? string.Empty,
            asset.PurchaseDate.ToString("yyyy-MM-dd"),
            asset.WarrantyExpiryDate?.ToString("yyyy-MM-dd") ?? string.Empty,
            asset.PurchaseCost?.ToString("0.00") ?? string.Empty,
            asset.LocationId?.ToString() ?? string.Empty,
            asset.DepartmentId?.ToString() ?? string.Empty,
            asset.VendorId?.ToString() ?? string.Empty
        }).ToList();

        return Result.Success(new ReportTable(
            "Assets",
            [
                "Asset Tag", "Name", "Category", "Status", "Serial Number", "Purchase Date",
                "Warranty Expiry", "Purchase Cost", "Location", "Department", "Vendor"
            ],
            rows));
    }
}

public sealed class GetAuditReportQueryHandler : IRequestHandler<GetAuditReportQuery, Result<ReportTable>>
{
    private const int PageSize = 100;
    private const int MaxPages = 100;

    private readonly IAuditRepository _audit;

    public GetAuditReportQueryHandler(IAuditRepository audit) => _audit = audit;

    public async Task<Result<ReportTable>> Handle(
        GetAuditReportQuery request, CancellationToken cancellationToken)
    {
        var rows = new List<IReadOnlyList<string>>();
        for (var page = 1; page <= MaxPages; page++)
        {
            var result = await _audit.SearchAsync(page, PageSize, cancellationToken);
            rows.AddRange(result.Items.Select(entry => (IReadOnlyList<string>)new[]
            {
                entry.OccurredAt.ToString("O"),
                entry.Actor,
                entry.Action,
                entry.EntityType,
                entry.EntityId?.ToString() ?? string.Empty,
                entry.Details ?? string.Empty
            }));
            if (result.Items.Count < PageSize)
            {
                break;
            }
        }

        return Result.Success(new ReportTable(
            "Audit Trail",
            ["Occurred At", "Actor", "Action", "Entity Type", "Entity Id", "Details"],
            rows));
    }
}
