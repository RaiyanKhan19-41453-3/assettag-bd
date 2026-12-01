using AssetTagBD.Application.Common.Interfaces;
using AssetTagBD.Application.Common.Models;
using AssetTagBD.Application.DTOs.Audit;
using AssetTagBD.Domain.Entities;
using FluentValidation;
using MediatR;

namespace AssetTagBD.Application.Features.Audit;

public sealed record GetAuditEntriesQuery(int PageNumber = 1, int PageSize = 20)
    : IRequest<Result<PagedResult<AuditEntryDto>>>;

public sealed class GetAuditEntriesQueryValidator : AbstractValidator<GetAuditEntriesQuery>
{
    public GetAuditEntriesQueryValidator()
    {
        RuleFor(x => x.PageNumber).InclusiveBetween(1, 100_000);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
    }
}

public sealed class GetAuditEntriesQueryHandler
    : IRequestHandler<GetAuditEntriesQuery, Result<PagedResult<AuditEntryDto>>>
{
    private readonly IAuditRepository _audit;
    private readonly IUserRepository _users;

    public GetAuditEntriesQueryHandler(IAuditRepository audit, IUserRepository users)
    {
        _audit = audit;
        _users = users;
    }

    public async Task<Result<PagedResult<AuditEntryDto>>> Handle(
        GetAuditEntriesQuery request,
        CancellationToken cancellationToken)
    {
        var page = await _audit.SearchAsync(request.PageNumber, request.PageSize, cancellationToken);
        var users = (await _users.GetAllAsync(cancellationToken))
            .ToDictionary(user => user.Id, user => user);

        var dtos = page.Items.Select(entry => new AuditEntryDto(
            entry.Id,
            entry.Action,
            entry.EntityType,
            entry.EntityId,
            ResolveActor(entry.Actor, users),
            entry.Details,
            entry.OccurredAt)).ToList();

        return Result.Success(PagedResult<AuditEntryDto>.Create(
            dtos, page.PageNumber, page.PageSize, page.TotalCount));
    }

    /// <summary>The append-only log stores the actor id as a pseudonym. Resolve
    /// current tenant users to a readable name/email at read time; anonymized
    /// accounts keep their pseudonym and unknown ids fall back to the raw value.</summary>
    private static string ResolveActor(string? actor, IReadOnlyDictionary<Guid, User> users)
    {
        if (string.IsNullOrWhiteSpace(actor)) return "System";
        if (!Guid.TryParse(actor, out var actorId)) return actor;
        if (!users.TryGetValue(actorId, out var user)) return actor;

        if (user.Email is not null &&
            user.Email.StartsWith("anonymized-", StringComparison.OrdinalIgnoreCase))
        {
            return user.Email;
        }
        if (!string.IsNullOrWhiteSpace(user.FullName)) return user.FullName;
        return string.IsNullOrWhiteSpace(user.Email) ? actor : user.Email;
    }
}
