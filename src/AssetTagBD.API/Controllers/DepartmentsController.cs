using AssetTagBD.API.Models.Requests;
using AssetTagBD.Application.Features.MasterData;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AssetTagBD.API.Controllers;

[ApiController]
[Authorize]
public sealed class DepartmentsController : ApiControllerBase
{
    private readonly IMediator _mediator;

    public DepartmentsController(IMediator mediator) => _mediator = mediator;

    [HttpGet]
    public async Task<IActionResult> GetAll(
        [FromQuery] bool? isActive,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 100,
        CancellationToken cancellationToken = default) =>
        ToArrayResult(await _mediator.Send(
            new GetDepartmentsQuery(isActive, pageNumber, pageSize), cancellationToken));

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken) =>
        ToActionResult(await _mediator.Send(new GetDepartmentByIdQuery(id), cancellationToken));

    [HttpPost]
    [Authorize(Roles = "SuperAdmin,ITManager")]
    public async Task<IActionResult> Create(
        [FromBody] CreateDepartmentCommand command, CancellationToken cancellationToken) =>
        ToActionResult(await _mediator.Send(command, cancellationToken));

    [HttpPut("{id:guid}")]
    [Authorize(Roles = "SuperAdmin,ITManager")]
    public async Task<IActionResult> Update(
        Guid id, [FromBody] UpdateDepartmentRequest request, CancellationToken cancellationToken) =>
        ToActionResult(await _mediator.Send(
            new UpdateDepartmentCommand(id, request.Name, request.Code, request.IsActive),
            cancellationToken));

    [HttpDelete("{id:guid}")]
    [Authorize(Roles = "SuperAdmin,ITManager")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken) =>
        ToActionResult(await _mediator.Send(new DeleteDepartmentCommand(id), cancellationToken));
}
