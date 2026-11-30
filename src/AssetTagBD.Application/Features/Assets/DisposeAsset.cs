using AssetTagBD.Application.Common.Extensions;
using AssetTagBD.Application.Common.Interfaces;
using AssetTagBD.Application.Common.Models;
using AssetTagBD.Application.DTOs.Assets;
using AssetTagBD.Domain.Enums;
using FluentValidation;
using MediatR;

namespace AssetTagBD.Application.Features.Assets;

public sealed record DisposeAssetCommand(Guid Id, string Reason, DateTime? DisposedAt = null)
    : IRequest<Result<AssetDto>>;

public sealed class DisposeAssetCommandValidator : AbstractValidator<DisposeAssetCommand>
{
    public DisposeAssetCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(1000);
        RuleFor(x => x.DisposedAt)
            .Must(date => !date.HasValue || date.Value <= DateTime.UtcNow)
            .WithMessage("Disposal date cannot be in the future.");
    }
}

public sealed class DisposeAssetCommandHandler : IRequestHandler<DisposeAssetCommand, Result<AssetDto>>
{
    private readonly IAssetRepository _assets;
    private readonly IAssignmentRepository _assignments;
    private readonly IMaintenanceLogRepository _maintenanceLogs;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserService _currentUser;

    public DisposeAssetCommandHandler(
        IAssetRepository assets,
        IAssignmentRepository assignments,
        IMaintenanceLogRepository maintenanceLogs,
        IUnitOfWork unitOfWork,
        ICurrentUserService currentUser)
    {
        _assets = assets;
        _assignments = assignments;
        _maintenanceLogs = maintenanceLogs;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
    }

    public async Task<Result<AssetDto>> Handle(
        DisposeAssetCommand request,
        CancellationToken cancellationToken)
    {
        if (!_currentUser.UserId.HasValue)
        {
            return Result.Failure<AssetDto>(AppErrors.Unauthorized("Authentication is required."));
        }

        var asset = await _assets.GetByIdWithDetailsAsync(request.Id, cancellationToken);
        if (asset is null)
        {
            return Result.Failure<AssetDto>(AppErrors.NotFound("Asset", request.Id));
        }

        if (asset.Status == AssetStatus.Disposed)
        {
            return Result.Failure<AssetDto>(AppErrors.Conflict("This asset is already disposed."));
        }

        var active = await _assignments.GetActiveByAssetIdAsync(asset.Id, cancellationToken);
        if (active is not null)
        {
            return Result.Failure<AssetDto>(AppErrors.Conflict(
                "Return the asset before disposing of it."));
        }

        var logs = await _maintenanceLogs.GetByAssetIdAsync(asset.Id, cancellationToken);
        if (logs.Any(log => log.Status is MaintenanceStatus.Reported or MaintenanceStatus.InProgress))
        {
            return Result.Failure<AssetDto>(AppErrors.Conflict(
                "Resolve open maintenance tickets before disposing of the asset."));
        }

        asset.Status = AssetStatus.Disposed;
        asset.DisposedAt = request.DisposedAt.AsUtc() ?? DateTime.UtcNow;
        asset.DisposalReason = request.Reason.Trim();
        asset.DisposedByUserId = _currentUser.UserId.Value;

        _assets.Update(asset);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(AssetDto.FromEntity(asset));
    }
}
