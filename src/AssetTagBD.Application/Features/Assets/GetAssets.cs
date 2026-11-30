using AssetTagBD.Application.Common.Interfaces;
using AssetTagBD.Application.Common.Models;
using AssetTagBD.Application.DTOs.Assets;
using AssetTagBD.Domain.Enums;
using FluentValidation;
using MediatR;

namespace AssetTagBD.Application.Features.Assets;

public sealed record GetAssetsQuery(
    AssetCategory? Category,
    AssetStatus? Status,
    string? Search,
    int PageNumber = 1,
    int PageSize = 12,
    string? SortBy = null,
    bool Descending = false,
    Guid? LocationId = null,
    Guid? DepartmentId = null,
    Guid? VendorId = null,
    decimal? MinCost = null,
    decimal? MaxCost = null) : IRequest<Result<PagedResult<AssetDto>>>;

public sealed class GetAssetsQueryValidator : AbstractValidator<GetAssetsQuery>
{
    public GetAssetsQueryValidator()
    {
        RuleFor(x => x.PageNumber).InclusiveBetween(1, 100_000);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x.Search).MaximumLength(200);
        RuleFor(x => x.MinCost).GreaterThanOrEqualTo(0).When(x => x.MinCost.HasValue);
        RuleFor(x => x.MaxCost).GreaterThanOrEqualTo(0).When(x => x.MaxCost.HasValue);
        RuleFor(x => x.MaxCost).GreaterThanOrEqualTo(x => x.MinCost!.Value)
            .When(x => x.MinCost.HasValue && x.MaxCost.HasValue)
            .WithMessage("MaxCost must be greater than or equal to MinCost.");
    }
}

public sealed class GetAssetsQueryHandler : IRequestHandler<GetAssetsQuery, Result<PagedResult<AssetDto>>>
{
    private readonly IAssetRepository _assets;
    private readonly IAssetExpansionRepository _expansion;
    private readonly ICustomFieldRepository _customFields;
    private readonly AssetLookups _lookups;

    public GetAssetsQueryHandler(
        IAssetRepository assets,
        IAssetExpansionRepository expansion,
        ICustomFieldRepository customFields,
        AssetLookups lookups)
    {
        _assets = assets;
        _expansion = expansion;
        _customFields = customFields;
        _lookups = lookups;
    }

    public async Task<Result<PagedResult<AssetDto>>> Handle(
        GetAssetsQuery request,
        CancellationToken cancellationToken)
    {
        var advanced = request.LocationId.HasValue || request.DepartmentId.HasValue ||
                       request.VendorId.HasValue || request.MinCost.HasValue || request.MaxCost.HasValue ||
                       string.Equals(request.SortBy, "cost", StringComparison.OrdinalIgnoreCase);

        var page = advanced
            ? await _expansion.AdvancedSearchAsync(
                request.Search, request.Category, request.Status,
                request.LocationId, request.DepartmentId, request.VendorId,
                request.MinCost, request.MaxCost,
                request.PageNumber, request.PageSize, request.SortBy, request.Descending,
                cancellationToken)
            : await _assets.SearchAsync(
                request.Category,
                request.Status,
                request.Search,
                request.PageNumber,
                request.PageSize,
                request.SortBy,
                request.Descending,
                cancellationToken);

        var dtos = new List<AssetDto>(page.Items.Count);
        foreach (var asset in page.Items)
        {
            var values = await AssetDto.ReadCustomValuesAsync(_customFields, asset.Id, cancellationToken);
            var names = await _lookups.GetNamesAsync(asset, cancellationToken);
            dtos.Add(AssetDto.FromEntity(
                asset,
                customFieldValues: values,
                vendorName: names.VendorName,
                locationName: names.LocationName,
                departmentName: names.DepartmentName));
        }

        return Result.Success(PagedResult<AssetDto>.Create(
            dtos, page.PageNumber, page.PageSize, page.TotalCount));
    }
}
