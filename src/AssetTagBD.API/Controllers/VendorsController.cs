using AssetTagBD.API.Models.Requests;
using AssetTagBD.Application.Features.MasterData;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AssetTagBD.API.Controllers;

[ApiController]
[Authorize]
public sealed class VendorsController : ApiControllerBase
{
    private readonly IMediator _mediator;

    public VendorsController(IMediator mediator) => _mediator = mediator;

    [HttpGet]
    public async Task<IActionResult> GetAll(
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 100,
        CancellationToken cancellationToken = default) =>
        ToArrayResult(await _mediator.Send(
            new GetVendorsQuery(pageNumber, pageSize), cancellationToken));

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken) =>
        ToActionResult(await _mediator.Send(new GetVendorByIdQuery(id), cancellationToken));

    [HttpPost]
    [Authorize(Roles = "SuperAdmin,ITManager")]
    public async Task<IActionResult> Create(
        [FromBody] CreateVendorCommand command, CancellationToken cancellationToken) =>
        ToActionResult(await _mediator.Send(command, cancellationToken));

    [HttpPut("{id:guid}")]
    [Authorize(Roles = "SuperAdmin,ITManager")]
    public async Task<IActionResult> Update(
        Guid id, [FromBody] UpdateVendorRequest request, CancellationToken cancellationToken) =>
        ToActionResult(await _mediator.Send(
            new UpdateVendorCommand(id, request.Name, request.ContactEmail, request.Phone, request.Address),
            cancellationToken));

    [HttpDelete("{id:guid}")]
    [Authorize(Roles = "SuperAdmin,ITManager")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken) =>
        ToActionResult(await _mediator.Send(new DeleteVendorCommand(id), cancellationToken));
}
