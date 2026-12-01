using AssetTagBD.Application.Common.Extensions;
using AssetTagBD.Application.Common.Interfaces;
using AssetTagBD.Application.Common.Models;
using AssetTagBD.Application.DTOs.Assets;
using AssetTagBD.Domain.Entities;
using AssetTagBD.Domain.Enums;
using FluentValidation;
using MediatR;

namespace AssetTagBD.Application.Features.Assets;

public sealed record TransferAssetCommand(
    Guid AssetId,
    Guid ToUserId,
    string? ConditionNotes,
    string? SignatureDataUrl,
    DateTime? DueDate) : IRequest<Result<AssetDto>>;

public sealed class TransferAssetCommandValidator : AbstractValidator<TransferAssetCommand>
{
    public TransferAssetCommandValidator()
    {
        RuleFor(x => x.AssetId).NotEmpty();
        RuleFor(x => x.ToUserId).NotEmpty();
        RuleFor(x => x.ConditionNotes).MaximumLength(1000);
        RuleFor(x => x.SignatureDataUrl).MaximumLength(4_000_000)
            .Must(url => string.IsNullOrWhiteSpace(url) ||
                         System.Text.RegularExpressions.Regex.IsMatch(url,
                             @"^data:image/(png|jpeg|gif|webp);base64,",
                             System.Text.RegularExpressions.RegexOptions.IgnoreCase))
            .WithMessage("SignatureDataUrl must be a data:image/(png|jpeg|gif|webp);base64, URL.");
    }
}

public sealed class TransferAssetCommandHandler : IRequestHandler<TransferAssetCommand, Result<AssetDto>>
{
    private readonly IAssetRepository _assets;
    private readonly IUserRepository _users;
    private readonly IAssignmentRepository _assignments;
    private readonly IMaintenanceLogRepository _maintenanceLogs;
    private readonly IOutboxWriter _outbox;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserService _currentUser;

    public TransferAssetCommandHandler(
        IAssetRepository assets,
        IUserRepository users,
        IAssignmentRepository assignments,
        IMaintenanceLogRepository maintenanceLogs,
        IOutboxWriter outbox,
        IUnitOfWork unitOfWork,
        ICurrentUserService currentUser)
    {
        _assets = assets;
        _users = users;
        _assignments = assignments;
        _maintenanceLogs = maintenanceLogs;
        _outbox = outbox;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
    }

    public async Task<Result<AssetDto>> Handle(
        TransferAssetCommand request,
        CancellationToken cancellationToken)
    {
        if (!_currentUser.UserId.HasValue)
        {
            return Result.Failure<AssetDto>(AppErrors.Unauthorized("Authentication is required."));
        }

        var asset = await _assets.GetByIdAsync(request.AssetId, cancellationToken);
        if (asset is null)
        {
            return Result.Failure<AssetDto>(AppErrors.NotFound("Asset", request.AssetId));
        }

        if (asset.Status == AssetStatus.Disposed)
        {
            return Result.Failure<AssetDto>(AppErrors.Conflict("A disposed asset cannot be transferred."));
        }

        var logs = await _maintenanceLogs.GetByAssetIdAsync(asset.Id, cancellationToken);
        if (logs.Any(log => log.Status is MaintenanceStatus.Reported or MaintenanceStatus.InProgress))
        {
            return Result.Failure<AssetDto>(AppErrors.Conflict(
                "Resolve open maintenance issues before transferring this asset."));
        }

        var active = await _assignments.GetActiveByAssetIdAsync(asset.Id, cancellationToken);
        if (active is null)
        {
            return Result.Failure<AssetDto>(
                AppErrors.Conflict("This asset does not have an active assignment."));
        }

        var toUser = await _users.GetByIdAsync(request.ToUserId, cancellationToken);
        if (toUser is null)
        {
            return Result.Failure<AssetDto>(AppErrors.NotFound("User", request.ToUserId));
        }
        if (toUser.Role != UserRole.Employee)
        {
            return Result.Failure<AssetDto>(AppErrors.Conflict(
                "Assets can only be assigned to employees."));
        }
        if (!toUser.IsActive)
        {
            return Result.Failure<AssetDto>(
                AppErrors.Conflict("An inactive user cannot be assigned an asset."));
        }

        var transferBy = await _users.GetByIdAsync(_currentUser.UserId.Value, cancellationToken);
        if (transferBy is null)
        {
            return Result.Failure<AssetDto>(AppErrors.Unauthorized("The current user no longer exists."));
        }

        var now = DateTime.UtcNow;
        var transaction = await _unitOfWork.BeginTransactionAsync(cancellationToken);

        try
        {
            active.ReturnedDate = now;
            if (!string.IsNullOrWhiteSpace(request.ConditionNotes))
            {
                active.ConditionNotes = string.IsNullOrWhiteSpace(active.ConditionNotes)
                    ? request.ConditionNotes.Trim()
                    : $"{active.ConditionNotes} | Transfer: {request.ConditionNotes.Trim()}";
            }

            var transferred = new Assignment
            {
                AssetId = asset.Id,
                Asset = asset,
                AssignedToUserId = toUser.Id,
                AssignedToUser = toUser,
                AssignedByUserId = transferBy.Id,
                AssignedByUser = transferBy,
                AssignedDate = now,
                ConditionNotes = string.IsNullOrWhiteSpace(request.ConditionNotes)
                    ? null : request.ConditionNotes.Trim(),
                DueDate = request.DueDate.AsUtc(),
                HandoverSignatureDataUrl = request.SignatureDataUrl,
                SignedAt = string.IsNullOrWhiteSpace(request.SignatureDataUrl) ? null : now,
                TenantId = asset.TenantId
            };

            await _assignments.AddAsync(transferred, cancellationToken);
            asset.Status = AssetStatus.Assigned;

            await _outbox.EnqueueAsync(
                "webhook:AssetAssigned",
                new { asset.Id, asset.AssetTag, ToUserId = toUser.Id },
                cancellationToken);

            await _unitOfWork.SaveChangesAsync(cancellationToken);
            if (transaction.IsOwner) await transaction.CommitAsync(cancellationToken);

            var updated = await _assets.GetWithDetailsAsync(asset.Id, cancellationToken)
                          ?? asset;
            return Result.Success(AssetDto.FromEntity(updated));
        }
        finally
        {
            await transaction.DisposeAsync();
        }
    }
}
