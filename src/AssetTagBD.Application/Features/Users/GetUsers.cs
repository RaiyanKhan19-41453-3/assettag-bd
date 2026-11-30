using AssetTagBD.Application.Common.Interfaces;
using AssetTagBD.Application.Common.Models;
using AssetTagBD.Application.DTOs.Users;
using AssetTagBD.Domain.Enums;
using FluentValidation;
using MediatR;

namespace AssetTagBD.Application.Features.Users;

/// <summary>Provides the employee/manager picker used by the assignment UI.</summary>
public sealed record GetUsersQuery(
    UserRole? Role,
    int PageNumber = 1,
    int PageSize = 100,
    bool IncludeInactive = false) : IRequest<Result<IReadOnlyList<UserDto>>>;

public sealed record GetUsersPagedQuery(
    UserRole? Role,
    int PageNumber = 1,
    int PageSize = 20,
    bool IncludeInactive = false) : IRequest<Result<PagedResult<UserDto>>>;

public sealed class GetUsersQueryValidator : AbstractValidator<GetUsersQuery>
{
    public GetUsersQueryValidator()
    {
        RuleFor(x => x.PageNumber).InclusiveBetween(1, 100_000);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
    }
}

public sealed class GetUsersPagedQueryValidator : AbstractValidator<GetUsersPagedQuery>
{
    public GetUsersPagedQueryValidator()
    {
        RuleFor(x => x.PageNumber).InclusiveBetween(1, 100_000);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
    }
}

public sealed class GetUsersQueryHandler : IRequestHandler<GetUsersQuery, Result<IReadOnlyList<UserDto>>>
{
    private readonly IUserRepository _users;

    public GetUsersQueryHandler(IUserRepository users) => _users = users;

    public async Task<Result<IReadOnlyList<UserDto>>> Handle(
        GetUsersQuery request, CancellationToken cancellationToken)
    {
        var dtos = await BuildDtosAsync(request.Role, request.IncludeInactive, cancellationToken);
        return Result.Success<IReadOnlyList<UserDto>>(dtos
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToList());
    }

    internal async Task<List<UserDto>> BuildDtosAsync(
        UserRole? role, bool includeInactive, CancellationToken cancellationToken)
    {
        var users = await _users.GetAllAsync(cancellationToken);
        return users
            .Where(u => (includeInactive || u.IsActive) && (!role.HasValue || u.Role == role.Value))
            .OrderBy(u => u.FullName)
            .Select(UserDto.FromEntity)
            .ToList();
    }
}

public sealed class GetUsersPagedQueryHandler
    : IRequestHandler<GetUsersPagedQuery, Result<PagedResult<UserDto>>>
{
    private readonly IUserRepository _users;

    public GetUsersPagedQueryHandler(IUserRepository users) => _users = users;

    public async Task<Result<PagedResult<UserDto>>> Handle(
        GetUsersPagedQuery request, CancellationToken cancellationToken)
    {
        var all = await _users.GetAllAsync(cancellationToken);
        var dtos = all
            .Where(u => (request.IncludeInactive || u.IsActive) &&
                        (!request.Role.HasValue || u.Role == request.Role.Value))
            .OrderBy(u => u.FullName)
            .Select(UserDto.FromEntity)
            .ToList();
        return Result.Success(PagedResult<UserDto>.Create(
            dtos.Skip((request.PageNumber - 1) * request.PageSize)
                .Take(request.PageSize).ToList(),
            request.PageNumber, request.PageSize, dtos.Count));
    }
}
