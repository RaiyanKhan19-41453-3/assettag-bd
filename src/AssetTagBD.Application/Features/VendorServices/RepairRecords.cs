using AssetTagBD.Application.Common.Extensions;
using AssetTagBD.Application.Common.Interfaces;
using AssetTagBD.Application.Common.Models;
using AssetTagBD.Application.DTOs.VendorServices;
using AssetTagBD.Domain.Entities;
using FluentValidation;
using MediatR;

namespace AssetTagBD.Application.Features.VendorServices;

internal static class RepairStatuses
{
    internal static readonly string[] Allowed = ["InRepair", "Returned", "Unrepairable"];

    internal static bool IsValid(string? status) =>
        status is null || Allowed.Contains(status, StringComparer.OrdinalIgnoreCase);

    internal static string Normalize(string? status) =>
        status is null ? "InRepair" : Allowed.First(x => x.Equals(status, StringComparison.OrdinalIgnoreCase));
}

public sealed record GetRepairRecordsQuery(Guid AssetId)
    : IRequest<Result<IReadOnlyList<RepairRecordDto>>>;

public sealed record CreateRepairRecordCommand(
    Guid AssetId,
    Guid? VendorId,
    string Description,
    DateTime? SentDate,
    DateTime? ReturnedDate,
    decimal? Cost,
    string? Status) : IRequest<Result<RepairRecordDto>>;

/// <summary>VendorId = null alone means "leave unchanged" for partial updates.
/// Set ClearVendor = true to explicitly clear the vendor of a repair record.</summary>
public sealed record UpdateRepairRecordCommand(
    Guid Id,
    Guid AssetId,
    Guid? VendorId = null,
    string? Description = null,
    DateTime? SentDate = null,
    DateTime? ReturnedDate = null,
    decimal? Cost = null,
    string? Status = null,
    bool ClearVendor = false) : IRequest<Result<RepairRecordDto>>;

public sealed record DeleteRepairRecordCommand(Guid AssetId, Guid Id) : IRequest<Result<bool>>;

public sealed class GetRepairRecordsQueryValidator : AbstractValidator<GetRepairRecordsQuery>
{
    public GetRepairRecordsQueryValidator() => RuleFor(x => x.AssetId).NotEmpty();
}

public sealed class CreateRepairRecordCommandValidator
    : AbstractValidator<CreateRepairRecordCommand>
{
    public CreateRepairRecordCommandValidator()
    {
        RuleFor(x => x.AssetId).NotEmpty();
        RuleFor(x => x.Description).NotEmpty().MaximumLength(2000);
        RuleFor(x => x.Status).Must(RepairStatuses.IsValid)
            .WithMessage("Status must be InRepair, Returned or Unrepairable.");
        RuleFor(x => x.Cost).InclusiveBetween(0m, 999999999999999.99m)
            .When(x => x.Cost.HasValue);
    }
}

public sealed class UpdateRepairRecordCommandValidator
    : AbstractValidator<UpdateRepairRecordCommand>
{
    public UpdateRepairRecordCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.AssetId).NotEmpty();
        RuleFor(x => x.Description).NotEmpty().MaximumLength(2000)
            .When(x => x.Description is not null);
        RuleFor(x => x.Status).Must(RepairStatuses.IsValid)
            .WithMessage("Status must be InRepair, Returned or Unrepairable.");
        RuleFor(x => x.Cost).InclusiveBetween(0m, 999999999999999.99m)
            .When(x => x.Cost.HasValue);
    }
}

public sealed class DeleteRepairRecordCommandValidator
    : AbstractValidator<DeleteRepairRecordCommand>
{
    public DeleteRepairRecordCommandValidator()
    {
        RuleFor(x => x.AssetId).NotEmpty();
        RuleFor(x => x.Id).NotEmpty();
    }
}

public sealed class GetRepairRecordsQueryHandler
    : IRequestHandler<GetRepairRecordsQuery, Result<IReadOnlyList<RepairRecordDto>>>
{
    private readonly IRepairRecordRepository _repairs;
    private readonly IAssetRepository _assets;

    public GetRepairRecordsQueryHandler(IRepairRecordRepository repairs, IAssetRepository assets)
    {
        _repairs = repairs;
        _assets = assets;
    }

    public async Task<Result<IReadOnlyList<RepairRecordDto>>> Handle(
        GetRepairRecordsQuery request, CancellationToken cancellationToken)
    {
        if (await _assets.GetByIdAsync(request.AssetId, cancellationToken) is null)
        {
            return Result.Failure<IReadOnlyList<RepairRecordDto>>(
                AppErrors.NotFound("Asset", request.AssetId));
        }

        var items = (await _repairs.GetForAssetAsync(request.AssetId, cancellationToken))
            .Select(RepairRecordDto.FromEntity).ToList();
        return Result.Success<IReadOnlyList<RepairRecordDto>>(items);
    }
}

public sealed class CreateRepairRecordCommandHandler
    : IRequestHandler<CreateRepairRecordCommand, Result<RepairRecordDto>>
{
    private readonly IRepairRecordRepository _repairs;
    private readonly IAssetRepository _assets;
    private readonly IVendorRepository _vendors;
    private readonly IUnitOfWork _unitOfWork;

    public CreateRepairRecordCommandHandler(
        IRepairRecordRepository repairs,
        IAssetRepository assets,
        IVendorRepository vendors,
        IUnitOfWork unitOfWork)
    {
        _repairs = repairs;
        _assets = assets;
        _vendors = vendors;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<RepairRecordDto>> Handle(
        CreateRepairRecordCommand request, CancellationToken cancellationToken)
    {
        var asset = await _assets.GetByIdAsync(request.AssetId, cancellationToken);
        if (asset is null)
        {
            return Result.Failure<RepairRecordDto>(AppErrors.NotFound("Asset", request.AssetId));
        }

        if (request.VendorId.HasValue &&
            await _vendors.GetByIdAsync(request.VendorId.Value, cancellationToken) is null)
        {
            return Result.Failure<RepairRecordDto>(AppErrors.NotFound("Vendor", request.VendorId.Value));
        }

        var repair = new RepairRecord
        {
            TenantId = asset.TenantId,
            AssetId = asset.Id,
            VendorId = request.VendorId,
            Description = request.Description.Trim(),
            SentDate = (request.SentDate ?? DateTime.UtcNow).AsUtc(),
            ReturnedDate = request.ReturnedDate.AsUtc(),
            Cost = request.Cost,
            Status = RepairStatuses.Normalize(request.Status)
        };

        await _repairs.AddAsync(repair, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(RepairRecordDto.FromEntity(repair));
    }
}

public sealed class UpdateRepairRecordCommandHandler
    : IRequestHandler<UpdateRepairRecordCommand, Result<RepairRecordDto>>
{
    private readonly IRepairRecordRepository _repairs;
    private readonly IVendorRepository _vendors;
    private readonly IUnitOfWork _unitOfWork;

    public UpdateRepairRecordCommandHandler(
        IRepairRecordRepository repairs,
        IVendorRepository vendors,
        IUnitOfWork unitOfWork)
    {
        _repairs = repairs;
        _vendors = vendors;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<RepairRecordDto>> Handle(
        UpdateRepairRecordCommand request, CancellationToken cancellationToken)
    {
        var repair = await _repairs.GetByIdAsync(request.Id, cancellationToken);
        if (repair is null || repair.AssetId != request.AssetId)
        {
            return Result.Failure<RepairRecordDto>(AppErrors.NotFound("Repair record", request.Id));
        }

        if (request.ClearVendor)
        {
            repair.VendorId = null;
        }
        else if (request.VendorId.HasValue)
        {
            if (await _vendors.GetByIdAsync(request.VendorId.Value, cancellationToken) is null)
            {
                return Result.Failure<RepairRecordDto>(AppErrors.NotFound("Vendor", request.VendorId.Value));
            }
            repair.VendorId = request.VendorId;
        }
        if (request.Description is not null) repair.Description = request.Description.Trim();
        if (request.SentDate.HasValue) repair.SentDate = request.SentDate.Value.AsUtc();
        if (request.ReturnedDate.HasValue) repair.ReturnedDate = request.ReturnedDate.Value.AsUtc();
        if (request.Cost.HasValue) repair.Cost = request.Cost;
        if (request.Status is not null) repair.Status = RepairStatuses.Normalize(request.Status);

        _repairs.Update(repair);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(RepairRecordDto.FromEntity(repair));
    }
}

public sealed class DeleteRepairRecordCommandHandler
    : IRequestHandler<DeleteRepairRecordCommand, Result<bool>>
{
    private readonly IRepairRecordRepository _repairs;
    private readonly IUnitOfWork _unitOfWork;

    public DeleteRepairRecordCommandHandler(
        IRepairRecordRepository repairs, IUnitOfWork unitOfWork)
    {
        _repairs = repairs;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<bool>> Handle(
        DeleteRepairRecordCommand request, CancellationToken cancellationToken)
    {
        var repair = await _repairs.GetByIdAsync(request.Id, cancellationToken);
        if (repair is null || repair.AssetId != request.AssetId)
        {
            return Result.Failure<bool>(AppErrors.NotFound("Repair record", request.Id));
        }

        _repairs.Remove(repair);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(true);
    }
}
