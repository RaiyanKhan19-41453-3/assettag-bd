using AssetTagBD.Application.Common.Interfaces;
using AssetTagBD.Application.Common.Models;
using AssetTagBD.Domain.Enums;
using FluentValidation;
using MediatR;

namespace AssetTagBD.Application.Features.Assets;

public sealed record DeleteAssetCommand(Guid Id) : IRequest<Result<bool>>;

public sealed class DeleteAssetCommandValidator : AbstractValidator<DeleteAssetCommand>
{
    public DeleteAssetCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
    }
}

public sealed class DeleteAssetCommandHandler : IRequestHandler<DeleteAssetCommand, Result<bool>>
{
    private readonly IAssetRepository _assets;
    private readonly IAssignmentRepository _assignments;
    private readonly IMaintenanceLogRepository _maintenanceLogs;
    private readonly IUnitOfWork _unitOfWork;

    public DeleteAssetCommandHandler(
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

    public async Task<Result<bool>> Handle(DeleteAssetCommand request, CancellationToken cancellationToken)
    {
        var asset = await _assets.GetByIdAsync(request.Id, cancellationToken);

        if (asset is null)
        {
            return Result.Failure<bool>(AppErrors.NotFound("Asset", request.Id));
        }

        if (asset.Status == AssetStatus.Disposed)
        {
            return Result.Failure<bool>(AppErrors.Conflict(
                "A disposed asset cannot be deleted; use the dispose workflow."));
        }

        var activeAssignment = await _assignments.GetActiveByAssetIdAsync(asset.Id, cancellationToken);
        if (activeAssignment is not null)
        {
            return Result.Failure<bool>(AppErrors.Conflict(
                "Return the asset before deleting it so the audit trail is preserved."));
        }

        var logs = await _maintenanceLogs.GetByAssetIdAsync(asset.Id, cancellationToken);
        if (logs.Any(log => log.Status is MaintenanceStatus.Reported or MaintenanceStatus.InProgress))
        {
            return Result.Failure<bool>(AppErrors.Conflict(
                "Resolve open maintenance tickets before deleting this asset."));
        }

        // Soft delete: the asset disappears from every filtered query, but its
        // assignment and maintenance history is preserved for the audit trail.
        asset.DeletedAt = DateTime.UtcNow;
        _assets.Update(asset);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(true);
    }
}
