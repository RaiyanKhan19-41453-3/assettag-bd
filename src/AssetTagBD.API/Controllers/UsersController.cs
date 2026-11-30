using AssetTagBD.Application.Features.Users;
using AssetTagBD.Domain.Enums;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AssetTagBD.API.Controllers;

[ApiController]
[Authorize(Roles = "SuperAdmin,ITManager")]
public sealed class UsersController : ApiControllerBase
{
    private readonly IMediator _mediator;

    public UsersController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll(
        [FromQuery] UserRole? role,
        [FromQuery] bool includeInactive = false,
        CancellationToken cancellationToken = default) =>
        ToActionResult(await _mediator.Send(
            new GetUsersQuery(role, IncludeInactive: includeInactive), cancellationToken));

    [HttpGet("paged")]
    public async Task<IActionResult> GetPaged(
        [FromQuery] UserRole? role,
        [FromQuery] bool includeInactive = false,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default) =>
        ToActionResult(await _mediator.Send(
            new GetUsersPagedQuery(role, pageNumber, pageSize, includeInactive), cancellationToken));

    [HttpPost("{id:guid}/deactivate")]
    [Authorize(Roles = "SuperAdmin")]
    public async Task<IActionResult> Deactivate(Guid id, CancellationToken cancellationToken) =>
        ToActionResult(await _mediator.Send(new DeactivateUserCommand(id), cancellationToken));

    [HttpPost("{id:guid}/reactivate")]
    [Authorize(Roles = "SuperAdmin")]
    public async Task<IActionResult> Reactivate(Guid id, CancellationToken cancellationToken) =>
        ToActionResult(await _mediator.Send(new ReactivateUserCommand(id), cancellationToken));

    [HttpPost("{id:guid}/change-role")]
    [Authorize(Roles = "SuperAdmin")]
    public async Task<IActionResult> ChangeRole(
        Guid id, [FromBody] ChangeRoleRequest request, CancellationToken cancellationToken) =>
        ToActionResult(await _mediator.Send(
            new ChangeUserRoleCommand(id, request.Role), cancellationToken));

    [HttpPost("{id:guid}/department")]
    [Authorize(Roles = "SuperAdmin")]
    public async Task<IActionResult> SetDepartment(
        Guid id, [FromBody] SetDepartmentRequest request, CancellationToken cancellationToken) =>
        ToActionResult(await _mediator.Send(
            new SetUserDepartmentCommand(id, request.DepartmentId), cancellationToken));
}

public sealed record ChangeRoleRequest(UserRole Role);

public sealed record SetDepartmentRequest(Guid? DepartmentId);
