using AssetTagBD.Application.Common.Interfaces;
using AssetTagBD.Application.Common.Models;
using AssetTagBD.Application.DTOs.Assets;
using MediatR;

namespace AssetTagBD.Application.Features.Assets;

public sealed record GetAssetByIdQuery(Guid Id) : IRequest<Result<AssetDto>>;

public sealed class GetAssetByIdQueryHandler : IRequestHandler<GetAssetByIdQuery, Result<AssetDto>>
{
    private readonly IAssetRepository _assets;
    private readonly IQrCodeService _qrCodeService;
    private readonly ICustomFieldRepository _customFields;
    private readonly AssetLookups _lookups;

    public GetAssetByIdQueryHandler(
        IAssetRepository assets,
        IQrCodeService qrCodeService,
        ICustomFieldRepository customFields,
        AssetLookups lookups)
    {
        _assets = assets;
        _qrCodeService = qrCodeService;
        _customFields = customFields;
        _lookups = lookups;
    }

    public async Task<Result<AssetDto>> Handle(GetAssetByIdQuery request, CancellationToken cancellationToken)
    {
        var asset = await _assets.GetWithDetailsAsync(request.Id, cancellationToken);

        if (asset is null)
        {
            return Result.Failure<AssetDto>(AppErrors.NotFound("Asset", request.Id));
        }

        var values = await AssetDto.ReadCustomValuesAsync(_customFields, asset.Id, cancellationToken);
        var names = await _lookups.GetNamesAsync(asset, cancellationToken);
        return Result.Success(AssetDto.FromEntity(
            asset, _qrCodeService.GenerateQrCodeBase64(asset.AssetTag), values,
            names.VendorName, names.LocationName, names.DepartmentName));
    }
}
