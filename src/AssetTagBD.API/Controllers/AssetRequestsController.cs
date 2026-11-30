using AssetTagBD.API.Models.Requests;
using AssetTagBD.Application.Features.AssetRequests;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AssetTagBD.API.Controllers;

[ApiController]
[Authorize]
[Route("api/asset-requests")]
public sealed class AssetRequestsController : ApiControllerBase
{
    private readonly IMediator _mediator;

    public AssetRequestsController(IMediator mediator) => _mediator = mediator;

    [HttpPost]
    public async Task<IActionResult> Create(
        [FromBody] CreateAssetRequestCommand command, CancellationToken cancellationToken) =>
        ToActionResult(await _mediator.Send(command, cancellationToken));

    [HttpGet]
    public async Task<IActionResult> GetAll(CancellationToken cancellationToken) =>
        ToActionResult(await _mediator.Send(new GetAllAssetRequestsQuery(), cancellationToken));

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken) =>
        ToActionResult(await _mediator.Send(new GetAssetRequestByIdQuery(id), cancellationToken));

    [HttpPost("{id:guid}/approve")]
    [Authorize(Roles = "SuperAdmin,ITManager")]
    public async Task<IActionResult> Approve(
        Guid id, [FromBody] ApproveAssetRequestCommand command, CancellationToken cancellationToken) =>
        ToActionResult(await _mediator.Send(command with { Id = id }, cancellationToken));

    [HttpPost("{id:guid}/reject")]
    [Authorize(Roles = "SuperAdmin,ITManager")]
    public async Task<IActionResult> Reject(
        Guid id, [FromBody] RejectAssetRequestCommand command, CancellationToken cancellationToken) =>
        ToActionResult(await _mediator.Send(command with { Id = id }, cancellationToken));

    [HttpPost("{id:guid}/fulfill")]
    [Authorize(Roles = "SuperAdmin,ITManager")]
    public async Task<IActionResult> Fulfill(
        Guid id, [FromBody] FulfillAssetRequestRequest request, CancellationToken cancellationToken) =>
        ToActionResult(await _mediator.Send(
            new FulfillAssetRequestCommand(id, request.AssetId), cancellationToken));
}
