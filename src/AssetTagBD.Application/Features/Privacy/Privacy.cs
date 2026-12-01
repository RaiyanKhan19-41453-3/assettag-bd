using AssetTagBD.Application.Common.Interfaces;
using AssetTagBD.Application.Common.Models;
using AssetTagBD.Application.DTOs.Privacy;
using AssetTagBD.Application.DTOs.Users;
using AssetTagBD.Application.Features.Users;
using AssetTagBD.Domain.Entities;
using AssetTagBD.Domain.Enums;
using FluentValidation;
using MediatR;

namespace AssetTagBD.Application.Features.Privacy;

public sealed record ExportUserDataQuery(string Email) : IRequest<Result<PrivacyExportDto>>;

public sealed class ExportUserDataQueryValidator : AbstractValidator<ExportUserDataQuery>
{
    public ExportUserDataQueryValidator() =>
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(256);
}

/// <summary>Erases the identifying fields of a user while preserving the immutable
/// audit trail. The account is deactivated, all sessions are revoked and its
/// TokenVersion is bumped so no old access token can be used again.</summary>
public sealed record AnonymizeUserCommand(Guid UserId) : IRequest<Result<UserDto>>;

public sealed class AnonymizeUserCommandValidator : AbstractValidator<AnonymizeUserCommand>
{
    public AnonymizeUserCommandValidator() => RuleFor(x => x.UserId).NotEmpty();
}

public sealed class ExportUserDataQueryHandler : IRequestHandler<ExportUserDataQuery, Result<PrivacyExportDto>>
{
    private readonly IUserRepository _users;
    private readonly IPrivacyDataRepository _privacyData;

    public ExportUserDataQueryHandler(IUserRepository users, IPrivacyDataRepository privacyData)
    {
        _users = users;
        _privacyData = privacyData;
    }

    public async Task<Result<PrivacyExportDto>> Handle(
        ExportUserDataQuery request, CancellationToken cancellationToken)
    {
        // GetByEmailAsync is tenant-filtered: another tenant's address is a 404.
        var user = await _users.GetByEmailAsync(
            request.Email.Trim().ToLowerInvariant(), cancellationToken);
        if (user is null)
        {
            return Result.Failure<PrivacyExportDto>(AppErrors.NotFound("User", request.Email));
        }

        var assignments = await _privacyData.GetAssignmentsForUserAsync(user.Id, cancellationToken);
        var requests = await _privacyData.GetRequestsForUserAsync(user.Id, cancellationToken);
        var auditEntries = await _privacyData.GetAuditEntriesForUserAsync(user.Id, cancellationToken);
        var files = await _privacyData.GetFilesForUserAsync(user.Id, cancellationToken);

        var profile = new PrivacyProfileDto(
            user.Id, user.FullName, user.Email, user.Role.ToString(), user.IsActive,
            user.CreatedAt, user.DeactivatedAt);

        return Result.Success(new PrivacyExportDto(
            profile,
            assignments.Select(assignment => new PrivacyAssignmentDto(
                assignment.Id,
                assignment.AssetId,
                assignment.Asset?.AssetTag ?? string.Empty,
                assignment.Asset?.Name ?? string.Empty,
                assignment.AssignedDate,
                assignment.ReturnedDate,
                assignment.ConditionNotes,
                assignment.DueDate)).ToList(),
            requests.Select(assetRequest => new PrivacyRequestDto(
                assetRequest.Id,
                assetRequest.Category,
                assetRequest.Description,
                assetRequest.NeededBy,
                assetRequest.Status.ToString(),
                assetRequest.ReviewedAt,
                assetRequest.DecisionNotes)).ToList(),
            auditEntries.Select(entry => new PrivacyAuditDto(
                entry.Id,
                entry.Action,
                entry.EntityType,
                entry.EntityId,
                entry.Details,
                entry.OccurredAt)).ToList(),
            files.Select(file => new PrivacyFileDto(
                file.Id,
                file.AssetId,
                file.FileName,
                file.ContentType,
                file.SizeBytes,
                file.Kind,
                file.UploadedAt)).ToList()));
    }
}

public sealed class AnonymizeUserCommandHandler : IRequestHandler<AnonymizeUserCommand, Result<UserDto>>
{
    private readonly IUserRepository _users;
    private readonly IRefreshTokenService _refreshTokens;
    private readonly IAuditWriter _audit;
    private readonly IUnitOfWork _unitOfWork;

    public AnonymizeUserCommandHandler(
        IUserRepository users,
        IRefreshTokenService refreshTokens,
        IAuditWriter audit,
        IUnitOfWork unitOfWork)
    {
        _users = users;
        _refreshTokens = refreshTokens;
        _audit = audit;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<UserDto>> Handle(
        AnonymizeUserCommand request, CancellationToken cancellationToken)
    {
        var user = await _users.GetByIdAsync(request.UserId, cancellationToken);
        if (user is null)
        {
            return Result.Failure<UserDto>(AppErrors.NotFound("User", request.UserId));
        }

        if (user.Role == UserRole.SuperAdmin && user.IsActive &&
            !await UserLifecycleRules.HasOtherActiveSuperAdminAsync(
                _users, user.Id, cancellationToken))
        {
            return Result.Failure<UserDto>(AppErrors.Conflict(
                "Cannot anonymize the last active SuperAdmin."));
        }

        var transaction = await _unitOfWork.BeginTransactionAsync(cancellationToken);
        try
        {
            var anonymized = $"anonymized-{user.Id}@invalid.local";
            user.FullName = anonymized;
            user.Email = anonymized;
            user.IsActive = false;
            user.DeactivatedAt = DateTime.UtcNow;
            user.TokenVersion++;
            user.TwoFactorSecret = null;
            user.SsoSubject = null;
            _users.Update(user);

            // RevokeAllForUserAsync saves in the same (still uncommitted) transaction.
            await _refreshTokens.RevokeAllForUserAsync(user.Id, cancellationToken);
            await _audit.RecordAsync(new AuditRecord(
                Action: "AnonymizeUser",
                EntityType: "User",
                EntityId: user.Id,
                // Never copy the erased identity or any other PII into the log.
                // The actor recorded here is the pseudonym, not the original email.
                Details: "{\"UserId\":\"" + user.Id + "\",\"Actor\":\"" + anonymized + "\"}",
                TenantId: user.TenantId),
                cancellationToken);
            await _unitOfWork.SaveChangesAsync(cancellationToken);
            if (transaction.IsOwner) await transaction.CommitAsync(cancellationToken);

            return Result.Success(UserDto.FromEntity(user));
        }
        finally
        {
            await transaction.DisposeAsync();
        }
    }
}
