using AssetTagBD.Application.Common.Interfaces;
using AssetTagBD.Application.Common.Models;
using AssetTagBD.Application.DTOs.Assignments;
using FluentValidation;
using MediatR;

namespace AssetTagBD.Application.Features.Assignments;

public sealed record GetAssignmentHistoryQuery(
    Guid AssetId,
    int PageNumber = 1,
    int PageSize = 100) : IRequest<Result<IReadOnlyList<AssignmentDto>>>;

public sealed record GetAssignmentHistoryPagedQuery(
    Guid AssetId,
    int PageNumber = 1,
    int PageSize = 20) : IRequest<Result<PagedResult<AssignmentDto>>>;

public sealed class GetAssignmentHistoryQueryValidator : AbstractValidator<GetAssignmentHistoryQuery>
{
    public GetAssignmentHistoryQueryValidator()
    {
        RuleFor(x => x.AssetId).NotEmpty();
        RuleFor(x => x.PageNumber).InclusiveBetween(1, 100_000);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
    }
}

public sealed class GetAssignmentHistoryPagedQueryValidator
    : AbstractValidator<GetAssignmentHistoryPagedQuery>
{
    public GetAssignmentHistoryPagedQueryValidator()
    {
        RuleFor(x => x.AssetId).NotEmpty();
        RuleFor(x => x.PageNumber).InclusiveBetween(1, 100_000);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
    }
}

public sealed class GetAssignmentHistoryQueryHandler
    : IRequestHandler<GetAssignmentHistoryQuery, Result<IReadOnlyList<AssignmentDto>>>
{
    private readonly IAssignmentRepository _assignments;

    public GetAssignmentHistoryQueryHandler(IAssignmentRepository assignments) =>
        _assignments = assignments;

    public async Task<Result<IReadOnlyList<AssignmentDto>>> Handle(
        GetAssignmentHistoryQuery request, CancellationToken cancellationToken)
    {
        var history = await _assignments.GetHistoryByAssetIdAsync(request.AssetId, cancellationToken);

        var dtos = history
            .OrderByDescending(a => a.AssignedDate)
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(AssignmentDto.FromEntity)
            .ToList();

        return Result.Success<IReadOnlyList<AssignmentDto>>(dtos);
    }
}

public sealed class GetAssignmentHistoryPagedQueryHandler
    : IRequestHandler<GetAssignmentHistoryPagedQuery, Result<PagedResult<AssignmentDto>>>
{
    private readonly IAssignmentRepository _assignments;

    public GetAssignmentHistoryPagedQueryHandler(IAssignmentRepository assignments) =>
        _assignments = assignments;

    public async Task<Result<PagedResult<AssignmentDto>>> Handle(
        GetAssignmentHistoryPagedQuery request, CancellationToken cancellationToken)
    {
        var history = await _assignments.GetHistoryByAssetIdAsync(request.AssetId, cancellationToken);
        var ordered = history.OrderByDescending(a => a.AssignedDate).ToList();
        var dtos = ordered
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(AssignmentDto.FromEntity)
            .ToList();

        return Result.Success(PagedResult<AssignmentDto>.Create(
            dtos, request.PageNumber, request.PageSize, ordered.Count));
    }
}
