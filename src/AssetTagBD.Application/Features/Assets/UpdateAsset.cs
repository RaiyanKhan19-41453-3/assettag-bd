using AssetTagBD.Application.Common.Extensions;
using AssetTagBD.Application.Common.Interfaces;
using AssetTagBD.Application.Common.Models;
using AssetTagBD.Application.DTOs.Assets;
using AssetTagBD.Domain.Enums;
using FluentValidation;
using MediatR;

namespace AssetTagBD.Application.Features.Assets;

public sealed record UpdateAssetCommand(
    Guid Id,
    string Name,
    AssetCategory Category,
    string? SerialNumber,
    DateTime PurchaseDate,
    DateTime? WarrantyExpiryDate,
    AssetStatus Status,
    Dictionary<string, string>? CustomFieldValues = null,
    decimal? PurchaseCost = null,
    Guid? VendorId = null,
    Guid? LocationId = null,
    Guid? DepartmentId = null,
    string? Barcode = null,
    int? UsefulLifeMonths = null) : IRequest<Result<AssetDto>>;

public sealed class UpdateAssetCommandValidator : AbstractValidator<UpdateAssetCommand>
{
    public UpdateAssetCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Category).IsInEnum();
        RuleFor(x => x.SerialNumber).MaximumLength(100);
        RuleFor(x => x.PurchaseDate).NotEmpty();
        RuleFor(x => x.Status).IsInEnum();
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

public sealed class UpdateAssetCommandHandler : IRequestHandler<UpdateAssetCommand, Result<AssetDto>>
{
    private readonly IAssetRepository _assets;
    private readonly IAssignmentRepository _assignments;
    private readonly IMaintenanceLogRepository _maintenanceLogs;
    private readonly ICustomFieldRepository _customFields;
    private readonly ILocationRepository _locations;
    private readonly IDepartmentRepository _departments;
    private readonly IVendorRepository _vendors;
    private readonly IUnitOfWork _unitOfWork;

    public UpdateAssetCommandHandler(
        IAssetRepository assets,
        IAssignmentRepository assignments,
        IMaintenanceLogRepository maintenanceLogs,
        ICustomFieldRepository customFields,
        ILocationRepository locations,
        IDepartmentRepository departments,
        IVendorRepository vendors,
        IUnitOfWork unitOfWork)
    {
        _assets = assets;
        _assignments = assignments;
        _maintenanceLogs = maintenanceLogs;
        _customFields = customFields;
        _locations = locations;
        _departments = departments;
        _vendors = vendors;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<AssetDto>> Handle(UpdateAssetCommand request, CancellationToken cancellationToken)
    {
        var asset = await _assets.GetByIdWithDetailsAsync(request.Id, cancellationToken);

        if (asset is null)
        {
            return Result.Failure<AssetDto>(AppErrors.NotFound("Asset", request.Id));
        }

        if (asset.Status == AssetStatus.Disposed || request.Status == AssetStatus.Disposed)
        {
            return Result.Failure<AssetDto>(AppErrors.Conflict(
                "A disposed asset cannot be updated; use the dispose workflow."));
        }

        // Status must stay consistent with the assignment record. Editing it
        // directly would leave the asset unassignable or unreturnable.
        var activeAssignment = await _assignments.GetActiveByAssetIdAsync(asset.Id, cancellationToken);
        if (request.Status == AssetStatus.Assigned && activeAssignment is null)
        {
            return Result.Failure<AssetDto>(AppErrors.Conflict(
                "Use the assign workflow to mark an asset as Assigned."));
        }

        if (request.Status is (AssetStatus.Available or AssetStatus.Retired) && activeAssignment is not null)
        {
            return Result.Failure<AssetDto>(AppErrors.Conflict(
                "Return the asset before changing its status."));
        }

        var logs = await _maintenanceLogs.GetByAssetIdAsync(asset.Id, cancellationToken);
        var hasOpenTicket = logs.Any(log => log.Status is MaintenanceStatus.Reported or MaintenanceStatus.InProgress);

        if (request.Status == AssetStatus.UnderMaintenance && !hasOpenTicket)
        {
            return Result.Failure<AssetDto>(AppErrors.Conflict(
                "Report a maintenance issue before marking the asset UnderMaintenance."));
        }

        if (hasOpenTicket && request.Status != AssetStatus.UnderMaintenance)
        {
            return Result.Failure<AssetDto>(AppErrors.Conflict(
                "Resolve open maintenance issues before changing the asset status."));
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

        asset.Name = request.Name.Trim();
        asset.Category = request.Category;
        asset.SerialNumber = string.IsNullOrWhiteSpace(request.SerialNumber) ? null : request.SerialNumber.Trim();
        asset.PurchaseDate = request.PurchaseDate.AsUtc();
        asset.WarrantyExpiryDate = request.WarrantyExpiryDate.AsUtc();
        asset.Status = request.Status;
        asset.PurchaseCost = request.PurchaseCost;
        asset.VendorId = request.VendorId;
        asset.LocationId = request.LocationId;
        asset.DepartmentId = request.DepartmentId;
        asset.Barcode = string.IsNullOrWhiteSpace(request.Barcode) ? null : request.Barcode.Trim();
        asset.UsefulLifeMonths = request.UsefulLifeMonths;

        _assets.Update(asset);

        // Always re-validate against the NEW category, merging stored values
        // with the request. Otherwise changing category can bypass required fields.
        var definitions = await _customFields.GetForCategoryAsync(request.Category, cancellationToken);
        var keysById = definitions.ToDictionary(d => d.Id.ToString(), d => d.Key);
        var stored = await _customFields.GetValuesAsync(asset.Id, cancellationToken);
        var merged = stored.ToDictionary(
            value => keysById.TryGetValue(value.DefinitionId.ToString(), out var key)
                ? key : value.DefinitionId.ToString(),
            value => value.Value ?? string.Empty);
        foreach (var supplied in request.CustomFieldValues ?? new Dictionary<string, string>())
        {
            merged[supplied.Key] = supplied.Value;
        }

        var (values, customError) = await AssetCustomFieldWriter.ValidateAndBuildAsync(
            _customFields, request.Category, asset.Id, asset.TenantId, merged, cancellationToken);
        if (customError is not null)
        {
            return Result.Failure<AssetDto>(AppErrors.BadRequest(customError));
        }
        await _customFields.ReplaceValuesAsync(asset.Id, values, cancellationToken);

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        var customValues = request.CustomFieldValues is null
            ? null
            : await AssetDto.ReadCustomValuesAsync(_customFields, asset.Id, cancellationToken);

        return Result.Success(AssetDto.FromEntity(asset, customFieldValues: customValues));
    }
}
