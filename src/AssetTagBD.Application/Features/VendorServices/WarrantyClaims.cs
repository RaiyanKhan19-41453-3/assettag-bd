using AssetTagBD.Application.Common.Extensions;
using AssetTagBD.Application.Common.Interfaces;
using AssetTagBD.Application.Common.Models;
using AssetTagBD.Application.DTOs.VendorServices;
using AssetTagBD.Domain.Entities;
using FluentValidation;
using MediatR;

namespace AssetTagBD.Application.Features.VendorServices;

internal static class WarrantyStatuses
{
    internal static readonly string[] Allowed = ["Open", "Approved", "Rejected", "Resolved"];

    internal static bool IsValid(string? status) =>
        status is null || Allowed.Contains(status, StringComparer.OrdinalIgnoreCase);

    internal static string Normalize(string? status) =>
        status is null ? "Open" : Allowed.First(x => x.Equals(status, StringComparison.OrdinalIgnoreCase));
}

public sealed record GetWarrantyClaimsQuery(Guid AssetId)
    : IRequest<Result<IReadOnlyList<WarrantyClaimDto>>>;

public sealed record CreateWarrantyClaimCommand(
    Guid AssetId,
    Guid? VendorId,
    string ClaimNumber,
    DateTime? ClaimDate,
    string Description,
    string? Status,
    decimal? ClaimAmount,
    string? Resolution,
    DateTime? ResolvedAt) : IRequest<Result<WarrantyClaimDto>>;

/// <summary>VendorId = null alone means "leave unchanged" for partial updates.
/// Set ClearVendor = true to explicitly clear the vendor of a warranty claim.</summary>
public sealed record UpdateWarrantyClaimCommand(
    Guid Id,
    Guid AssetId,
    Guid? VendorId = null,
    string? ClaimNumber = null,
    DateTime? ClaimDate = null,
    string? Description = null,
    string? Status = null,
    decimal? ClaimAmount = null,
    string? Resolution = null,
    DateTime? ResolvedAt = null,
    bool ClearVendor = false) : IRequest<Result<WarrantyClaimDto>>;

public sealed record DeleteWarrantyClaimCommand(Guid AssetId, Guid Id) : IRequest<Result<bool>>;

public sealed class GetWarrantyClaimsQueryValidator : AbstractValidator<GetWarrantyClaimsQuery>
{
    public GetWarrantyClaimsQueryValidator() => RuleFor(x => x.AssetId).NotEmpty();
}

public sealed class CreateWarrantyClaimCommandValidator
    : AbstractValidator<CreateWarrantyClaimCommand>
{
    public CreateWarrantyClaimCommandValidator()
    {
        RuleFor(x => x.AssetId).NotEmpty();
        RuleFor(x => x.ClaimNumber).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Description).NotEmpty().MaximumLength(2000);
        RuleFor(x => x.Status).Must(WarrantyStatuses.IsValid)
            .WithMessage("Status must be Open, Approved, Rejected or Resolved.");
        RuleFor(x => x.ClaimAmount).InclusiveBetween(0m, 999999999999999.99m)
            .When(x => x.ClaimAmount.HasValue);
        RuleFor(x => x.Resolution).MaximumLength(2000);
    }
}

public sealed class UpdateWarrantyClaimCommandValidator
    : AbstractValidator<UpdateWarrantyClaimCommand>
{
    public UpdateWarrantyClaimCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.AssetId).NotEmpty();
        RuleFor(x => x.ClaimNumber).NotEmpty().MaximumLength(100)
            .When(x => x.ClaimNumber is not null);
        RuleFor(x => x.Description).NotEmpty().MaximumLength(2000)
            .When(x => x.Description is not null);
        RuleFor(x => x.Status).Must(WarrantyStatuses.IsValid)
            .WithMessage("Status must be Open, Approved, Rejected or Resolved.");
        RuleFor(x => x.ClaimAmount).InclusiveBetween(0m, 999999999999999.99m)
            .When(x => x.ClaimAmount.HasValue);
        RuleFor(x => x.Resolution).MaximumLength(2000);
    }
}

public sealed class DeleteWarrantyClaimCommandValidator
    : AbstractValidator<DeleteWarrantyClaimCommand>
{
    public DeleteWarrantyClaimCommandValidator()
    {
        RuleFor(x => x.AssetId).NotEmpty();
        RuleFor(x => x.Id).NotEmpty();
    }
}

public sealed class GetWarrantyClaimsQueryHandler
    : IRequestHandler<GetWarrantyClaimsQuery, Result<IReadOnlyList<WarrantyClaimDto>>>
{
    private readonly IWarrantyClaimRepository _claims;
    private readonly IAssetRepository _assets;

    public GetWarrantyClaimsQueryHandler(IWarrantyClaimRepository claims, IAssetRepository assets)
    {
        _claims = claims;
        _assets = assets;
    }

    public async Task<Result<IReadOnlyList<WarrantyClaimDto>>> Handle(
        GetWarrantyClaimsQuery request, CancellationToken cancellationToken)
    {
        if (await _assets.GetByIdAsync(request.AssetId, cancellationToken) is null)
        {
            return Result.Failure<IReadOnlyList<WarrantyClaimDto>>(
                AppErrors.NotFound("Asset", request.AssetId));
        }

        var items = (await _claims.GetForAssetAsync(request.AssetId, cancellationToken))
            .Select(WarrantyClaimDto.FromEntity).ToList();
        return Result.Success<IReadOnlyList<WarrantyClaimDto>>(items);
    }
}

public sealed class CreateWarrantyClaimCommandHandler
    : IRequestHandler<CreateWarrantyClaimCommand, Result<WarrantyClaimDto>>
{
    private readonly IWarrantyClaimRepository _claims;
    private readonly IAssetRepository _assets;
    private readonly IVendorRepository _vendors;
    private readonly IUnitOfWork _unitOfWork;

    public CreateWarrantyClaimCommandHandler(
        IWarrantyClaimRepository claims,
        IAssetRepository assets,
        IVendorRepository vendors,
        IUnitOfWork unitOfWork)
    {
        _claims = claims;
        _assets = assets;
        _vendors = vendors;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<WarrantyClaimDto>> Handle(
        CreateWarrantyClaimCommand request, CancellationToken cancellationToken)
    {
        var asset = await _assets.GetByIdAsync(request.AssetId, cancellationToken);
        if (asset is null)
        {
            return Result.Failure<WarrantyClaimDto>(AppErrors.NotFound("Asset", request.AssetId));
        }

        var claimNumber = request.ClaimNumber.Trim();
        if (await _claims.ClaimNumberExistsAsync(claimNumber, null, cancellationToken))
        {
            return Result.Failure<WarrantyClaimDto>(AppErrors.Conflict(
                $"A warranty claim with number '{claimNumber}' already exists."));
        }

        if (request.VendorId.HasValue &&
            await _vendors.GetByIdAsync(request.VendorId.Value, cancellationToken) is null)
        {
            return Result.Failure<WarrantyClaimDto>(
                AppErrors.NotFound("Vendor", request.VendorId.Value));
        }

        var claim = new WarrantyClaim
        {
            TenantId = asset.TenantId,
            AssetId = asset.Id,
            VendorId = request.VendorId,
            ClaimNumber = claimNumber,
            ClaimDate = (request.ClaimDate ?? DateTime.UtcNow).AsUtc(),
            Description = request.Description.Trim(),
            Status = WarrantyStatuses.Normalize(request.Status),
            ClaimAmount = request.ClaimAmount,
            Resolution = string.IsNullOrWhiteSpace(request.Resolution) ? null : request.Resolution.Trim(),
            ResolvedAt = request.ResolvedAt.AsUtc()
        };

        await _claims.AddAsync(claim, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(WarrantyClaimDto.FromEntity(claim));
    }
}

public sealed class UpdateWarrantyClaimCommandHandler
    : IRequestHandler<UpdateWarrantyClaimCommand, Result<WarrantyClaimDto>>
{
    private readonly IWarrantyClaimRepository _claims;
    private readonly IVendorRepository _vendors;
    private readonly IUnitOfWork _unitOfWork;

    public UpdateWarrantyClaimCommandHandler(
        IWarrantyClaimRepository claims,
        IVendorRepository vendors,
        IUnitOfWork unitOfWork)
    {
        _claims = claims;
        _vendors = vendors;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<WarrantyClaimDto>> Handle(
        UpdateWarrantyClaimCommand request, CancellationToken cancellationToken)
    {
        var claim = await _claims.GetByIdAsync(request.Id, cancellationToken);
        if (claim is null || claim.AssetId != request.AssetId)
        {
            return Result.Failure<WarrantyClaimDto>(AppErrors.NotFound("Warranty claim", request.Id));
        }

        if (request.ClaimNumber is not null)
        {
            var number = request.ClaimNumber.Trim();
            if (await _claims.ClaimNumberExistsAsync(number, claim.Id, cancellationToken))
            {
                return Result.Failure<WarrantyClaimDto>(AppErrors.Conflict(
                    $"A warranty claim with number '{number}' already exists."));
            }
            claim.ClaimNumber = number;
        }
        if (request.ClearVendor)
        {
            claim.VendorId = null;
        }
        else if (request.VendorId.HasValue)
        {
            if (await _vendors.GetByIdAsync(request.VendorId.Value, cancellationToken) is null)
            {
                return Result.Failure<WarrantyClaimDto>(
                    AppErrors.NotFound("Vendor", request.VendorId.Value));
            }
            claim.VendorId = request.VendorId;
        }
        if (request.ClaimDate.HasValue) claim.ClaimDate = request.ClaimDate.Value.AsUtc();
        if (request.Description is not null) claim.Description = request.Description.Trim();
        if (request.Status is not null) claim.Status = WarrantyStatuses.Normalize(request.Status);
        if (request.ClaimAmount.HasValue) claim.ClaimAmount = request.ClaimAmount;
        if (request.Resolution is not null)
        {
            claim.Resolution = string.IsNullOrWhiteSpace(request.Resolution) ? null : request.Resolution.Trim();
        }
        if (request.ResolvedAt.HasValue) claim.ResolvedAt = request.ResolvedAt.Value.AsUtc();

        _claims.Update(claim);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(WarrantyClaimDto.FromEntity(claim));
    }
}

public sealed class DeleteWarrantyClaimCommandHandler
    : IRequestHandler<DeleteWarrantyClaimCommand, Result<bool>>
{
    private readonly IWarrantyClaimRepository _claims;
    private readonly IUnitOfWork _unitOfWork;

    public DeleteWarrantyClaimCommandHandler(
        IWarrantyClaimRepository claims, IUnitOfWork unitOfWork)
    {
        _claims = claims;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<bool>> Handle(
        DeleteWarrantyClaimCommand request, CancellationToken cancellationToken)
    {
        var claim = await _claims.GetByIdAsync(request.Id, cancellationToken);
        if (claim is null || claim.AssetId != request.AssetId)
        {
            return Result.Failure<bool>(AppErrors.NotFound("Warranty claim", request.Id));
        }

        _claims.Remove(claim);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(true);
    }
}
