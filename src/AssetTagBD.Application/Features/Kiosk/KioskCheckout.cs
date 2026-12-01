using System.Net;
using System.Text.RegularExpressions;
using AssetTagBD.Application.Common.Interfaces;
using AssetTagBD.Application.Common.Models;
using AssetTagBD.Application.DTOs.Kiosk;
using AssetTagBD.Domain.Entities;
using AssetTagBD.Domain.Enums;
using FluentValidation;
using MediatR;

namespace AssetTagBD.Application.Features.Kiosk;

/// <summary>Supervised self-service checkout. The assignment and its photo proof
/// are written in a single transaction so a receipt can never exist without an
/// assignment (or vice versa).</summary>
public sealed record CheckoutKioskAssetCommand(
    string AssetTag,
    Guid UserId,
    string? PhotoDataUrl = null,
    string? Notes = null) : IRequest<Result<KioskCheckoutResultDto>>;

internal static class KioskPhoto
{
    private static readonly Regex DataUrlPattern = new(
        @"^data:image/(png|jpeg|gif|webp);base64,",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    internal const int MaxDataUrlLength = 2_000_000;

    internal static bool IsValid(string? dataUrl) =>
        !string.IsNullOrWhiteSpace(dataUrl) &&
        dataUrl.Length <= MaxDataUrlLength &&
        DataUrlPattern.IsMatch(dataUrl);
}

public sealed class CheckoutKioskAssetCommandValidator : AbstractValidator<CheckoutKioskAssetCommand>
{
    public CheckoutKioskAssetCommandValidator()
    {
        RuleFor(x => x.AssetTag).NotEmpty().MaximumLength(100);
        RuleFor(x => x.UserId).NotEmpty();
        RuleFor(x => x.PhotoDataUrl)
            .Must(value => string.IsNullOrWhiteSpace(value) || KioskPhoto.IsValid(value))
            .WithMessage("PhotoDataUrl must be a data:image/(png|jpeg|gif|webp);base64, URL.")
            .MaximumLength(KioskPhoto.MaxDataUrlLength);
        RuleFor(x => x.Notes).MaximumLength(1000);
    }
}

public sealed record GetKioskTransactionsQuery : IRequest<Result<IReadOnlyList<KioskTransactionDto>>>;

/// <summary>Closes a kiosk checkout and returns the asset, mirroring ReturnAsset.</summary>
public sealed record ReturnKioskAssetCommand(Guid Id) : IRequest<Result<KioskTransactionDto>>;

public sealed class ReturnKioskAssetCommandValidator : AbstractValidator<ReturnKioskAssetCommand>
{
    public ReturnKioskAssetCommandValidator() => RuleFor(x => x.Id).NotEmpty();
}

public sealed class CheckoutKioskAssetCommandHandler
    : IRequestHandler<CheckoutKioskAssetCommand, Result<KioskCheckoutResultDto>>
{
    private readonly IAssetRepository _assets;
    private readonly IUserRepository _users;
    private readonly IAssignmentRepository _assignments;
    private readonly IKioskTransactionRepository _transactions;
    private readonly IOutboxWriter _outbox;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserService _currentUser;

    public CheckoutKioskAssetCommandHandler(
        IAssetRepository assets,
        IUserRepository users,
        IAssignmentRepository assignments,
        IKioskTransactionRepository transactions,
        IOutboxWriter outbox,
        IUnitOfWork unitOfWork,
        ICurrentUserService currentUser)
    {
        _assets = assets;
        _users = users;
        _assignments = assignments;
        _transactions = transactions;
        _outbox = outbox;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
    }

    public async Task<Result<KioskCheckoutResultDto>> Handle(
        CheckoutKioskAssetCommand request, CancellationToken cancellationToken)
    {
        if (!_currentUser.UserId.HasValue)
        {
            return Result.Failure<KioskCheckoutResultDto>(
                AppErrors.Unauthorized("Authentication is required."));
        }

        if (!string.IsNullOrWhiteSpace(request.PhotoDataUrl) &&
            !KioskPhoto.IsValid(request.PhotoDataUrl))
        {
            return Result.Failure<KioskCheckoutResultDto>(AppErrors.BadRequest(
                "PhotoDataUrl must be a data:image/(png|jpeg|gif|webp);base64, URL of at most 2,000,000 characters."));
        }

        var tag = request.AssetTag.Trim().ToUpperInvariant();
        var scanned = await _assets.GetByTagAsync(tag, cancellationToken);
        if (scanned is null)
        {
            return Result.Failure<KioskCheckoutResultDto>(AppErrors.NotFound("Asset", request.AssetTag));
        }

        // Tag lookup is no-tracking; load the same row as tracked so the status
        // change is persisted by the single SaveChanges below.
        var asset = await _assets.GetByIdAsync(scanned.Id, cancellationToken);
        if (asset is null)
        {
            return Result.Failure<KioskCheckoutResultDto>(AppErrors.NotFound("Asset", request.AssetTag));
        }

        if (asset.Status == AssetStatus.Disposed)
        {
            return Result.Failure<KioskCheckoutResultDto>(
                AppErrors.Conflict("A disposed asset cannot be checked out."));
        }

        if (asset.Status != AssetStatus.Available)
        {
            return Result.Failure<KioskCheckoutResultDto>(
                AppErrors.Conflict("Only an available asset can be checked out."));
        }

        var user = await _users.GetByIdAsync(request.UserId, cancellationToken);
        if (user is null)
        {
            return Result.Failure<KioskCheckoutResultDto>(AppErrors.NotFound("User", request.UserId));
        }

        if (user.Role != AssetTagBD.Domain.Enums.UserRole.Employee)
        {
            return Result.Failure<KioskCheckoutResultDto>(AppErrors.Conflict(
                "Assets can only be assigned to employees."));
        }
        if (!user.IsActive)
        {
            return Result.Failure<KioskCheckoutResultDto>(
                AppErrors.Conflict("An inactive user cannot check out an asset."));
        }

        var operatorUser = await _users.GetByIdAsync(_currentUser.UserId.Value, cancellationToken);
        if (operatorUser is null)
        {
            return Result.Failure<KioskCheckoutResultDto>(
                AppErrors.Unauthorized("The current user no longer exists."));
        }

        var now = DateTime.UtcNow;
        var notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim();
        var transaction = await _unitOfWork.BeginTransactionAsync(cancellationToken);
        try
        {
            var assignment = new Assignment
            {
                AssetId = asset.Id,
                AssignedToUserId = user.Id,
                AssignedByUserId = operatorUser.Id,
                AssignedDate = now,
                ConditionNotes = notes,
                TenantId = asset.TenantId
            };
            var checkout = new KioskTransaction
            {
                AssetId = asset.Id,
                UserId = user.Id,
                OperatorUserId = operatorUser.Id,
                AssignmentId = assignment.Id,
                PhotoDataUrl = string.IsNullOrWhiteSpace(request.PhotoDataUrl) ? null : request.PhotoDataUrl,
                Notes = notes,
                CheckedOutAt = now,
                TenantId = asset.TenantId
            };

            await _assignments.AddAsync(assignment, cancellationToken);
            await _transactions.AddAsync(checkout, cancellationToken);
            asset.Status = AssetStatus.Assigned;
            await _outbox.EnqueueAsync(
                "webhook:AssetAssigned",
                new { asset.Id, asset.AssetTag, ToUserId = user.Id },
                cancellationToken);
            await _unitOfWork.SaveChangesAsync(cancellationToken);
            if (transaction.IsOwner) await transaction.CommitAsync(cancellationToken);

            var html = BuildReceipt(asset.AssetTag, asset.Name, user.FullName, now,
                checkout.PhotoDataUrl, notes);
            return Result.Success(new KioskCheckoutResultDto(
                checkout.Id, asset.AssetTag, asset.Name, user.FullName, now, html));
        }
        finally
        {
            await transaction.DisposeAsync();
        }
    }

    /// <summary>Only allow-list elements and attributes are emitted; the frontend
    /// renders this receipt inline after sanitising it.</summary>
    internal static string BuildReceipt(
        string assetTag, string assetName, string userName, DateTime checkedOutAt,
        string? photoDataUrl, string? notes)
    {
        static string Encode(string? value) => WebUtility.HtmlEncode(value ?? string.Empty);

        var photo = KioskPhoto.IsValid(photoDataUrl)
            ? $"<img src=\"{Encode(photoDataUrl)}\" alt=\"Photo proof\" width=\"200\" />"
            : string.Empty;
        var noteRow = string.IsNullOrWhiteSpace(notes)
            ? string.Empty
            : $"<p><strong>Notes:</strong> {Encode(notes)}</p>";

        return "<div class=\"kiosk-receipt\">" +
               "<h2>Asset checkout receipt</h2>" +
               "<table>" +
               $"<tr><th>Asset tag</th><td>{Encode(assetTag)}</td></tr>" +
               $"<tr><th>Asset</th><td>{Encode(assetName)}</td></tr>" +
               $"<tr><th>Checked out to</th><td>{Encode(userName)}</td></tr>" +
               $"<tr><th>Checked out at</th><td>{Encode(checkedOutAt.ToString("u"))}</td></tr>" +
               "</table>" +
               noteRow + photo +
               "</div>";
    }
}

public sealed class GetKioskTransactionsQueryHandler
    : IRequestHandler<GetKioskTransactionsQuery, Result<IReadOnlyList<KioskTransactionDto>>>
{
    private readonly IKioskTransactionRepository _transactions;
    private readonly IAssetRepository _assets;
    private readonly IUserRepository _users;

    public GetKioskTransactionsQueryHandler(
        IKioskTransactionRepository transactions,
        IAssetRepository assets,
        IUserRepository users)
    {
        _transactions = transactions;
        _assets = assets;
        _users = users;
    }

    public async Task<Result<IReadOnlyList<KioskTransactionDto>>> Handle(
        GetKioskTransactionsQuery request, CancellationToken cancellationToken)
    {
        var records = await _transactions.GetWithDetailsAsync(cancellationToken);
        var items = new List<KioskTransactionDto>(records.Count);
        foreach (var record in records)
        {
            items.Add(await ToDtoAsync(record, _assets, _users, cancellationToken));
        }
        return Result.Success<IReadOnlyList<KioskTransactionDto>>(items);
    }

    internal static async Task<KioskTransactionDto> ToDtoAsync(
        KioskTransaction transaction,
        IAssetRepository assets,
        IUserRepository users,
        CancellationToken cancellationToken)
    {
        var asset = await assets.GetByIdAsync(transaction.AssetId, cancellationToken);
        var user = await users.GetByIdAsync(transaction.UserId, cancellationToken);
        return new KioskTransactionDto(
            transaction.Id,
            transaction.AssetId,
            asset?.AssetTag ?? string.Empty,
            asset?.Name ?? string.Empty,
            transaction.UserId,
            user?.FullName ?? string.Empty,
            transaction.PhotoDataUrl,
            transaction.Notes,
            transaction.CheckedOutAt,
            transaction.ReturnedAt);
    }
}

public sealed class ReturnKioskAssetCommandHandler
    : IRequestHandler<ReturnKioskAssetCommand, Result<KioskTransactionDto>>
{
    private readonly IKioskTransactionRepository _transactions;
    private readonly IAssetRepository _assets;
    private readonly IUserRepository _users;
    private readonly IAssignmentRepository _assignments;
    private readonly IMaintenanceLogRepository _maintenanceLogs;
    private readonly IOutboxWriter _outbox;
    private readonly IUnitOfWork _unitOfWork;

    public ReturnKioskAssetCommandHandler(
        IKioskTransactionRepository transactions,
        IAssetRepository assets,
        IUserRepository users,
        IAssignmentRepository assignments,
        IMaintenanceLogRepository maintenanceLogs,
        IOutboxWriter outbox,
        IUnitOfWork unitOfWork)
    {
        _transactions = transactions;
        _assets = assets;
        _users = users;
        _assignments = assignments;
        _maintenanceLogs = maintenanceLogs;
        _outbox = outbox;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<KioskTransactionDto>> Handle(
        ReturnKioskAssetCommand request, CancellationToken cancellationToken)
    {
        var transaction = await _transactions.GetWithDetailsByIdAsync(request.Id, cancellationToken);
        if (transaction is null)
        {
            return Result.Failure<KioskTransactionDto>(
                AppErrors.NotFound("KioskTransaction", request.Id));
        }

        // Idempotent: a double-click from the kiosk must not corrupt the trail.
        if (transaction.ReturnedAt.HasValue)
        {
            return Result.Success(await GetKioskTransactionsQueryHandler.ToDtoAsync(
                transaction, _assets, _users, cancellationToken));
        }

        var asset = await _assets.GetByIdAsync(transaction.AssetId, cancellationToken);
        if (asset is null)
        {
            return Result.Failure<KioskTransactionDto>(
                AppErrors.NotFound("Asset", transaction.AssetId));
        }

        var now = DateTime.UtcNow;
        var work = await _unitOfWork.BeginTransactionAsync(cancellationToken);
        try
        {
            if (asset is not null && asset.Status == AssetStatus.Disposed)
            {
                return Result.Failure<KioskTransactionDto>(
                    AppErrors.Conflict("A disposed asset cannot be returned."));
            }

            Assignment? active;
            if (transaction.AssignmentId.HasValue)
            {
                active = await _assignments.GetByIdAsync(transaction.AssignmentId.Value, cancellationToken);
                if (active is null || active.AssetId != transaction.AssetId)
                {
                    return Result.Failure<KioskTransactionDto>(
                        AppErrors.Conflict("The assignment for this kiosk checkout could not be found."));
                }
                if (active.AssignedToUserId != transaction.UserId ||
                    active.AssignedByUserId != transaction.OperatorUserId)
                {
                    return Result.Failure<KioskTransactionDto>(
                        AppErrors.Conflict("The assignment does not match this kiosk checkout."));
                }
                if (active.ReturnedDate.HasValue)
                {
                    return Result.Failure<KioskTransactionDto>(
                        AppErrors.Conflict("The assignment for this kiosk checkout is already closed."));
                }
            }
            else
            {
                // Legacy fallback for pre-AssignmentId rows.
                active = await _assignments.GetActiveByAssetIdAsync(transaction.AssetId, cancellationToken);
                if (active is null)
                {
                    return Result.Failure<KioskTransactionDto>(
                        AppErrors.Conflict("The assignment for this kiosk checkout is already closed."));
                }
                if (active.AssignedToUserId != transaction.UserId)
                {
                    return Result.Failure<KioskTransactionDto>(
                        AppErrors.Conflict("The asset was reassigned after kiosk checkout."));
                }
                var assignedAtDelta = (active.AssignedDate - transaction.CheckedOutAt).Duration();
                if (active.AssignedByUserId != transaction.OperatorUserId ||
                    assignedAtDelta > TimeSpan.FromSeconds(2))
                {
                    return Result.Failure<KioskTransactionDto>(
                        AppErrors.Conflict("The active assignment does not match this kiosk checkout."));
                }
            }

            {
                active.ReturnedDate = now;
                _assignments.Update(active);

                if (asset is not null)
                {
                    var tickets = await _maintenanceLogs.GetByAssetIdAsync(
                        transaction.AssetId, cancellationToken);
                    asset.Status = tickets.Any(ticket =>
                        ticket.Status is MaintenanceStatus.Reported or MaintenanceStatus.InProgress)
                        ? AssetStatus.UnderMaintenance
                        : AssetStatus.Available;
                }
            }

            transaction.ReturnedAt = now;
            await _outbox.EnqueueAsync(
                "webhook:AssetReturned",
                new { transaction.AssetId, asset?.AssetTag, transaction.UserId },
                cancellationToken);
            await _unitOfWork.SaveChangesAsync(cancellationToken);
            if (work.IsOwner) await work.CommitAsync(cancellationToken);

            return Result.Success(await GetKioskTransactionsQueryHandler.ToDtoAsync(
                transaction, _assets, _users, cancellationToken));
        }
        finally
        {
            await work.DisposeAsync();
        }
    }
}
