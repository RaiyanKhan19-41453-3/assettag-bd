using AssetTagBD.Application.Common.Extensions;
using AssetTagBD.Application.Common.Interfaces;
using AssetTagBD.Application.Common.Models;
using AssetTagBD.Application.DTOs.Assets;
using AssetTagBD.Application.Features.Platform;
using AssetTagBD.Domain.Entities;
using AssetTagBD.Domain.Enums;
using FluentValidation;
using MediatR;

namespace AssetTagBD.Application.Features.Assets;

public sealed record CreateAssetCommand(
    string? AssetTag,
    string Name,
    AssetCategory Category,
    string? SerialNumber,
    DateTime PurchaseDate,
    DateTime? WarrantyExpiryDate,
    Dictionary<string, string>? CustomFieldValues = null,
    decimal? PurchaseCost = null,
    Guid? VendorId = null,
    Guid? LocationId = null,
    Guid? DepartmentId = null,
    string? Barcode = null,
    int? UsefulLifeMonths = null) : IRequest<Result<AssetDto>>;

public sealed class CreateAssetCommandValidator : AbstractValidator<CreateAssetCommand>
{
    public CreateAssetCommandValidator()
    {
        RuleFor(x => x.AssetTag).MaximumLength(100);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Category).IsInEnum();
        RuleFor(x => x.SerialNumber).MaximumLength(100);
        RuleFor(x => x.PurchaseDate).NotEmpty();
        RuleFor(x => x.WarrantyExpiryDate)
            .GreaterThan(x => x.PurchaseDate)
            .When(x => x.WarrantyExpiryDate.HasValue)
            .WithMessage("Warranty expiry date must be after the purchase date.");
        RuleFor(x => x.CustomFieldValues).Must(values => values is null ||
            values.Keys.All(key => !string.IsNullOrWhiteSpace(key) && key.Length <= 100))
            .WithMessage("Custom field keys must be non-empty and at most 100 characters.");
        RuleFor(x => x.PurchaseCost).GreaterThanOrEqualTo(0).When(x => x.PurchaseCost.HasValue);
        RuleFor(x => x.Barcode).MaximumLength(100);
        RuleFor(x => x.UsefulLifeMonths).InclusiveBetween(1, 1200).When(x => x.UsefulLifeMonths.HasValue);
    }
}

public sealed class CreateAssetCommandHandler : IRequestHandler<CreateAssetCommand, Result<AssetDto>>
{
    private readonly IAssetRepository _assets;
    private readonly IQrCodeService _qrCodeService;
    private readonly IAssetTagGenerator _tagGenerator;
    private readonly ICustomFieldRepository _customFields;
    private readonly ILocationRepository _locations;
    private readonly IDepartmentRepository _departments;
    private readonly IVendorRepository _vendors;
    private readonly IOutboxWriter _outbox;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserService _currentUser;
    private readonly IServiceProvider _services;

    public CreateAssetCommandHandler(
        IAssetRepository assets,
        IQrCodeService qrCodeService,
        IAssetTagGenerator tagGenerator,
        ICustomFieldRepository customFields,
        ILocationRepository locations,
        IDepartmentRepository departments,
        IVendorRepository vendors,
        IOutboxWriter outbox,
        IUnitOfWork unitOfWork,
        ICurrentUserService currentUser,
        IServiceProvider services)
    {
        _assets = assets;
        _qrCodeService = qrCodeService;
        _tagGenerator = tagGenerator;
        _customFields = customFields;
        _locations = locations;
        _departments = departments;
        _vendors = vendors;
        _outbox = outbox;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _services = services;
    }

    public async Task<Result<AssetDto>> Handle(CreateAssetCommand request, CancellationToken cancellationToken)
    {
        if (!_currentUser.TenantId.HasValue)
        {
            return Result.Failure<AssetDto>(AppErrors.Unauthorized("An active tenant is required."));
        }

        var tenantId = _currentUser.TenantId.Value;
        var (_, maxAssets) = await PlanLimits.ResolveAsync(_services, cancellationToken);

        // Serialize MaxAssets quota checks per tenant so two concurrent creates
        // cannot both pass the count check and exceed the plan.
        var transaction = await _unitOfWork.BeginTransactionAsync(cancellationToken);
        try
        {
            await _unitOfWork.AcquireAdvisoryLockAsync($"tenant:{tenantId}:max-assets", cancellationToken);

            if (await _assets.CountAllAsync(cancellationToken) >= maxAssets)
            {
                return Result.Failure<AssetDto>(AppErrors.Conflict("Plan limit reached"));
            }

            var assetTag = string.IsNullOrWhiteSpace(request.AssetTag)
                ? await _tagGenerator.GenerateAsync(request.Category, cancellationToken)
                : request.AssetTag.Trim().ToUpperInvariant();

            if (await _assets.TagExistsAsync(assetTag, cancellationToken))
            {
                return Result.Failure<AssetDto>(AppErrors.Conflict($"Asset tag '{assetTag}' is already in use."));
            }

            if (request.LocationId.HasValue &&
                await _locations.GetByIdAsync(request.LocationId.Value, cancellationToken) is null)
            {
                return Result.Failure<AssetDto>(AppErrors.NotFound("Location", request.LocationId.Value));
            }
            if (request.DepartmentId.HasValue &&
                await _departments.GetByIdAsync(request.DepartmentId.Value, cancellationToken) is null)
            {
                return Result.Failure<AssetDto>(AppErrors.NotFound("Department", request.DepartmentId.Value));
            }
            if (request.VendorId.HasValue &&
                await _vendors.GetByIdAsync(request.VendorId.Value, cancellationToken) is null)
            {
                return Result.Failure<AssetDto>(AppErrors.NotFound("Vendor", request.VendorId.Value));
            }

            var asset = new Asset
            {
                AssetTag = assetTag,
                Name = request.Name.Trim(),
                Category = request.Category,
                SerialNumber = string.IsNullOrWhiteSpace(request.SerialNumber) ? null : request.SerialNumber.Trim(),
                PurchaseDate = request.PurchaseDate.AsUtc(),
                WarrantyExpiryDate = request.WarrantyExpiryDate.AsUtc(),
                Status = AssetStatus.Available,
                PurchaseCost = request.PurchaseCost,
                VendorId = request.VendorId,
                LocationId = request.LocationId,
                DepartmentId = request.DepartmentId,
                Barcode = string.IsNullOrWhiteSpace(request.Barcode) ? null : request.Barcode.Trim(),
                UsefulLifeMonths = request.UsefulLifeMonths,
                TenantId = tenantId
            };

            await _assets.AddAsync(asset, cancellationToken);

            var (builtCustomValues, customValueError) = await AssetCustomFieldWriter.ValidateAndBuildAsync(
                _customFields, asset.Category, asset.Id, asset.TenantId,
                request.CustomFieldValues, cancellationToken);
            if (customValueError is not null)
            {
                return Result.Failure<AssetDto>(AppErrors.BadRequest(customValueError));
            }
            if (builtCustomValues.Count > 0)
            {
                await _customFields.ReplaceValuesAsync(asset.Id, builtCustomValues, cancellationToken);
            }

            await _outbox.EnqueueAsync("webhook:AssetCreated", new { asset.Id, asset.AssetTag }, cancellationToken);
            await _unitOfWork.SaveChangesAsync(cancellationToken);
            if (transaction.IsOwner) await transaction.CommitAsync(cancellationToken);

            var qrCode = _qrCodeService.GenerateQrCodeBase64(asset.AssetTag);
            var customValues = request.CustomFieldValues is null
                ? null
                : await AssetDto.ReadCustomValuesAsync(_customFields, asset.Id, cancellationToken);

            return Result.Success(AssetDto.FromEntity(asset, qrCode, customValues));
        }
        finally
        {
            await transaction.DisposeAsync();
        }
    }
}
