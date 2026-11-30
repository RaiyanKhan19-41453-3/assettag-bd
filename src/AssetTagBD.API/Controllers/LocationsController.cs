using AssetTagBD.API.Models.Requests;
using AssetTagBD.Application.Features.MasterData;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AssetTagBD.API.Controllers;

[ApiController]
[Authorize]
public sealed class LocationsController : ApiControllerBase
{
    private readonly IMediator _mediator;

    public LocationsController(IMediator mediator) => _mediator = mediator;

    [HttpGet]
    public async Task<IActionResult> GetAll(
        [FromQuery] bool? isActive,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 100,
        CancellationToken cancellationToken = default) =>
        ToArrayResult(await _mediator.Send(
            new GetLocationsQuery(isActive, pageNumber, pageSize), cancellationToken));

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken) =>
        ToActionResult(await _mediator.Send(new GetLocationByIdQuery(id), cancellationToken));

    [HttpPost]
    [Authorize(Roles = "SuperAdmin,ITManager")]
    public async Task<IActionResult> Create(
        [FromBody] CreateLocationCommand command, CancellationToken cancellationToken) =>
        ToActionResult(await _mediator.Send(command, cancellationToken));

    [HttpPut("{id:guid}")]
    [Authorize(Roles = "SuperAdmin,ITManager")]
    public async Task<IActionResult> Update(
        Guid id, [FromBody] UpdateLocationRequest request, CancellationToken cancellationToken) =>
        ToActionResult(await _mediator.Send(
            new UpdateLocationCommand(
                id, request.Name, request.Code, request.Address, request.ParentId, request.IsActive),
            cancellationToken));

    [HttpDelete("{id:guid}")]
    [Authorize(Roles = "SuperAdmin,ITManager")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken) =>
        ToActionResult(await _mediator.Send(new DeleteLocationCommand(id), cancellationToken));
}
