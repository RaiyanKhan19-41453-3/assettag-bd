using AssetTagBD.Application.Common.Extensions;
using AssetTagBD.Application.Common.Interfaces;
using AssetTagBD.Application.Common.Models;
using AssetTagBD.Application.DTOs.Assets;
using AssetTagBD.Domain.Entities;
using AssetTagBD.Domain.Enums;
using FluentValidation;
using MediatR;

namespace AssetTagBD.Application.Features.Assets;

public sealed record BulkUpdateAssetsCommand(
    IReadOnlyList<Guid> Ids,
    AssetStatus? Status = null,
    Guid? LocationId = null,
    Guid? DepartmentId = null,
    Guid? VendorId = null) : IRequest<Result<BulkOperationResultDto>>;

public sealed record BulkAssignAssetsCommand(
    IReadOnlyList<Guid> Ids,
    Guid AssignedToUserId,
    DateTime? DueDate = null) : IRequest<Result<BulkOperationResultDto>>;

public sealed record BulkDeleteAssetsCommand(IReadOnlyList<Guid> Ids)
    : IRequest<Result<BulkOperationResultDto>>;

public sealed record GetDuplicateAssetsQuery : IRequest<Result<IReadOnlyList<DuplicateGroupDto>>>;

public sealed class BulkUpdateAssetsCommandValidator : AbstractValidator<BulkUpdateAssetsCommand>
{
    public BulkUpdateAssetsCommandValidator()
    {
        RuleFor(x => x.Ids).NotEmpty().Must(ids => ids.Count <= 500)
            .WithMessage("A bulk operation may include at most 500 assets.");
        RuleFor(x => x.Status).IsInEnum().When(x => x.Status.HasValue);
        RuleFor(x => x.Status)
            .Must(status => status != AssetStatus.Disposed)
            .When(x => x.Status.HasValue)
            .WithMessage("Disposal requires DisposeAssetCommand (SuperAdmin, reason and safety checks).");
    }
}

public sealed class BulkAssignAssetsCommandValidator : AbstractValidator<BulkAssignAssetsCommand>
{
    public BulkAssignAssetsCommandValidator()
    {
        RuleFor(x => x.Ids).NotEmpty().Must(ids => ids.Count <= 500)
            .WithMessage("A bulk operation may include at most 500 assets.");
        RuleFor(x => x.AssignedToUserId).NotEmpty();
    }
}

public sealed class BulkDeleteAssetsCommandValidator : AbstractValidator<BulkDeleteAssetsCommand>
{
    public BulkDeleteAssetsCommandValidator() =>
        RuleFor(x => x.Ids).NotEmpty().Must(ids => ids.Count <= 500)
            .WithMessage("A bulk operation may include at most 500 assets.");
}

public sealed class BulkUpdateAssetsCommandHandler
    : IRequestHandler<BulkUpdateAssetsCommand, Result<BulkOperationResultDto>>
{
    private readonly IAssetRepository _assets;
    private readonly IAssignmentRepository _assignments;
    private readonly IMaintenanceLogRepository _maintenanceLogs;
    private readonly ILocationRepository _locations;
    private readonly IDepartmentRepository _departments;
    private readonly IVendorRepository _vendors;
    private readonly IUnitOfWork _unitOfWork;

    public BulkUpdateAssetsCommandHandler(
        IAssetRepository assets,
        IAssignmentRepository assignments,
        IMaintenanceLogRepository maintenanceLogs,
        ILocationRepository locations,
        IDepartmentRepository departments,
        IVendorRepository vendors,
        IUnitOfWork unitOfWork)
    {
        _assets = assets;
        _assignments = assignments;
        _maintenanceLogs = maintenanceLogs;
        _locations = locations;
        _departments = departments;
        _vendors = vendors;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<BulkOperationResultDto>> Handle(
        BulkUpdateAssetsCommand request, CancellationToken cancellationToken)
    {
        // Defence in depth: disposal must go through DisposeAssetCommand, which
        // enforces SuperAdmin, a reason, active assignment/open ticket checks and
        // disposal metadata. A direct bulk status change must never bypass it.
        if (request.Status == AssetStatus.Disposed)
        {
            throw new ValidationException(
                "Disposal requires DisposeAssetCommand (SuperAdmin, reason and safety checks).");
        }

        var ids = request.Ids.Distinct().ToList();
        var errors = new List<string>();
        var changed = new List<Asset>();

        var invalidReference = await FindInvalidReferenceAsync(request, cancellationToken);
        if (invalidReference is not null)
        {
            errors.AddRange(ids.Select(id => $"{id}: {invalidReference}"));
            return Result.Success(new BulkOperationResultDto(0, errors.Count, errors));
        }

        foreach (var id in ids)
        {
            var asset = await _assets.GetByIdAsync(id, cancellationToken);
            if (asset is null)
            {
                errors.Add($"{id}: asset was not found.");
                continue;
            }

            if (asset.Status == AssetStatus.Disposed)
            {
                errors.Add($"{id}: a disposed asset cannot be bulk-updated; use the dispose workflow.");
                continue;
            }

            var active = await _assignments.GetActiveByAssetIdAsync(id, cancellationToken);
            var logs = await _maintenanceLogs.GetByAssetIdAsync(id, cancellationToken);
            var hasOpenTicket = logs.Any(log =>
                log.Status is MaintenanceStatus.Reported or MaintenanceStatus.InProgress);

            if (request.Status.HasValue)
            {
                var status = request.Status.Value;
                if (status == AssetStatus.Assigned && active is null)
                {
                    errors.Add($"{id}: use the assign workflow to mark an asset as Assigned.");
                    continue;
                }

                if (status is AssetStatus.Available or AssetStatus.Retired && active is not null)
                {
                    errors.Add($"{id}: return the asset before changing its status.");
                    continue;
                }

                if (status == AssetStatus.UnderMaintenance && !hasOpenTicket)
                {
                    errors.Add($"{id}: report a maintenance issue before marking the asset UnderMaintenance.");
                    continue;
                }

                if (hasOpenTicket && status != AssetStatus.UnderMaintenance)
                {
                    errors.Add($"{id}: resolve open maintenance issues before changing the status.");
                    continue;
                }
            }

            if (request.Status.HasValue) asset.Status = request.Status.Value;
            if (request.LocationId.HasValue) asset.LocationId = request.LocationId;
            if (request.DepartmentId.HasValue) asset.DepartmentId = request.DepartmentId;
            if (request.VendorId.HasValue) asset.VendorId = request.VendorId;
            changed.Add(asset);
        }

        await CommitIfAnyAsync(changed, cancellationToken);
        return Result.Success(new BulkOperationResultDto(changed.Count, errors.Count, errors));
    }

    private async Task<string?> FindInvalidReferenceAsync(
        BulkUpdateAssetsCommand request, CancellationToken cancellationToken)
    {
        if (request.LocationId.HasValue &&
            await _locations.GetByIdAsync(request.LocationId.Value, cancellationToken) is null)
        {
            return $"Location '{request.LocationId.Value}' was not found.";
        }
        if (request.DepartmentId.HasValue &&
            await _departments.GetByIdAsync(request.DepartmentId.Value, cancellationToken) is null)
        {
            return $"Department '{request.DepartmentId.Value}' was not found.";
        }
        if (request.VendorId.HasValue &&
            await _vendors.GetByIdAsync(request.VendorId.Value, cancellationToken) is null)
        {
            return $"Vendor '{request.VendorId.Value}' was not found.";
        }
        return null;
    }

    private async Task CommitIfAnyAsync(
        IReadOnlyList<Asset> changed, CancellationToken cancellationToken)
    {
        if (changed.Count == 0) return;
        var transaction = await _unitOfWork.BeginTransactionAsync(cancellationToken);
        try
        {
            await _unitOfWork.SaveChangesAsync(cancellationToken);
            if (transaction.IsOwner) await transaction.CommitAsync(cancellationToken);
        }
        finally
        {
            await transaction.DisposeAsync();
        }
    }
}

public sealed class BulkAssignAssetsCommandHandler
    : IRequestHandler<BulkAssignAssetsCommand, Result<BulkOperationResultDto>>
{
    private readonly IAssetRepository _assets;
    private readonly IUserRepository _users;
    private readonly IAssignmentRepository _assignments;
    private readonly IOutboxWriter _outbox;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserService _currentUser;

    public BulkAssignAssetsCommandHandler(
        IAssetRepository assets,
        IUserRepository users,
        IAssignmentRepository assignments,
        IOutboxWriter outbox,
        IUnitOfWork unitOfWork,
        ICurrentUserService currentUser)
    {
        _assets = assets;
        _users = users;
        _assignments = assignments;
        _outbox = outbox;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
    }

    public async Task<Result<BulkOperationResultDto>> Handle(
        BulkAssignAssetsCommand request, CancellationToken cancellationToken)
    {
        var ids = request.Ids.Distinct().ToList();
        var errors = new List<string>();

        var assignee = await _users.GetByIdAsync(request.AssignedToUserId, cancellationToken);
        if (assignee is null)
        {
            errors.AddRange(ids.Select(id => $"{id}: user '{request.AssignedToUserId}' was not found."));
            return Result.Success(new BulkOperationResultDto(0, errors.Count, errors));
        }

        if (!assignee.IsActive || assignee.Role != UserRole.Employee)
        {
            errors.AddRange(ids.Select(id => $"{id}: assets can only be assigned to active employees."));
            return Result.Success(new BulkOperationResultDto(0, errors.Count, errors));
        }

        // Never fabricate an actor from the assignee: AssignedByUserId must be a
        // real, resolved operator so the assignment trail cannot be forged.
        if (!_currentUser.UserId.HasValue ||
            await _users.GetByIdAsync(_currentUser.UserId.Value, cancellationToken) is null)
        {
            return Result.Failure<BulkOperationResultDto>(AppErrors.Unauthorized(
                "The current user could not be resolved."));
        }
        var operatorId = _currentUser.UserId.Value;

        var transaction = await _unitOfWork.BeginTransactionAsync(cancellationToken);
        try
        {
            var succeeded = 0;
            foreach (var id in ids)
            {
                var asset = await _assets.GetByIdAsync(id, cancellationToken);
                if (asset is null)
                {
                    errors.Add($"{id}: asset was not found.");
                    continue;
                }

                if (asset.Status == AssetStatus.Disposed || asset.Status != AssetStatus.Available)
                {
                    errors.Add($"{id}: only an available asset can be assigned.");
                    continue;
                }

                if (await _assignments.GetActiveByAssetIdAsync(id, cancellationToken) is not null)
                {
                    errors.Add($"{id}: the asset already has an active assignment.");
                    continue;
                }

                var assignment = new Assignment
                {
                    AssetId = asset.Id,
                    Asset = asset,
                    AssignedToUserId = assignee.Id,
                    AssignedToUser = assignee,
                    AssignedByUserId = operatorId,
                    DueDate = request.DueDate.AsUtc(),
                    AssignedDate = DateTime.UtcNow,
                    TenantId = asset.TenantId
                };
                await _assignments.AddAsync(assignment, cancellationToken);
                asset.Status = AssetStatus.Assigned;
                await _outbox.EnqueueAsync(
                    "webhook:AssetAssigned",
                    new { asset.Id, asset.AssetTag, ToUserId = assignee.Id },
                    cancellationToken);
                succeeded++;
            }

            if (succeeded > 0) await _unitOfWork.SaveChangesAsync(cancellationToken);
            if (transaction.IsOwner) await transaction.CommitAsync(cancellationToken);
            return Result.Success(new BulkOperationResultDto(succeeded, errors.Count, errors));
        }
        finally
        {
            await transaction.DisposeAsync();
        }
    }
}

public sealed class BulkDeleteAssetsCommandHandler
    : IRequestHandler<BulkDeleteAssetsCommand, Result<BulkOperationResultDto>>
{
    private readonly IAssetRepository _assets;
    private readonly IAssignmentRepository _assignments;
    private readonly IMaintenanceLogRepository _maintenanceLogs;
    private readonly IUnitOfWork _unitOfWork;

    public BulkDeleteAssetsCommandHandler(
        IAssetRepository assets,
        IAssignmentRepository assignments,
        IMaintenanceLogRepository maintenanceLogs,
        IUnitOfWork unitOfWork)
    {
        _assets = assets;
        _assignments = assignments;
        _maintenanceLogs = maintenanceLogs;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<BulkOperationResultDto>> Handle(
        BulkDeleteAssetsCommand request, CancellationToken cancellationToken)
    {
        var ids = request.Ids.Distinct().ToList();
        var errors = new List<string>();
        var now = DateTime.UtcNow;
        var transaction = await _unitOfWork.BeginTransactionAsync(cancellationToken);

        try
        {
            var succeeded = 0;
            foreach (var id in ids)
            {
                var asset = await _assets.GetByIdAsync(id, cancellationToken);
                if (asset is null)
                {
                    errors.Add($"{id}: asset was not found.");
                    continue;
                }

                if (asset.DeletedAt.HasValue)
                {
                    errors.Add($"{id}: asset was already deleted.");
                    continue;
                }

                if (asset.Status == AssetStatus.Disposed)
                {
                    errors.Add($"{id}: a disposed asset cannot be deleted; use the dispose workflow.");
                    continue;
                }

                if (await _assignments.GetActiveByAssetIdAsync(id, cancellationToken) is not null)
                {
                    errors.Add($"{id}: return the asset before deleting it so the audit trail is preserved.");
                    continue;
                }

                var logs = await _maintenanceLogs.GetByAssetIdAsync(id, cancellationToken);
                if (logs.Any(log => log.Status is MaintenanceStatus.Reported or MaintenanceStatus.InProgress))
                {
                    errors.Add($"{id}: resolve open maintenance tickets before deleting this asset.");
                    continue;
                }

                // Soft delete: history stays intact for audit and export.
                asset.DeletedAt = now;
                succeeded++;
            }

            if (succeeded == 0)
            {
                return Result.Failure<BulkOperationResultDto>(AppErrors.Conflict(
                    errors.Count > 0 ? errors[0] : "No assets were deleted."));
            }

            await _unitOfWork.SaveChangesAsync(cancellationToken);
            if (transaction.IsOwner) await transaction.CommitAsync(cancellationToken);
            return Result.Success(new BulkOperationResultDto(succeeded, errors.Count, errors));
        }
        finally
        {
            await transaction.DisposeAsync();
        }
    }
}

public sealed class GetDuplicateAssetsQueryHandler
    : IRequestHandler<GetDuplicateAssetsQuery, Result<IReadOnlyList<DuplicateGroupDto>>>
{
    private readonly IDuplicateAssetRepository _duplicates;

    public GetDuplicateAssetsQueryHandler(IDuplicateAssetRepository duplicates) => _duplicates = duplicates;

    public async Task<Result<IReadOnlyList<DuplicateGroupDto>>> Handle(
        GetDuplicateAssetsQuery request, CancellationToken cancellationToken) =>
        Result.Success(await _duplicates.GetDuplicatesAsync(cancellationToken));
}
