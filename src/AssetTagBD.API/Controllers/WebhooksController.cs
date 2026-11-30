using AssetTagBD.API.Models.Requests;
using AssetTagBD.Application.Features.Integrations;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AssetTagBD.API.Controllers;

[ApiController]
[Authorize(Roles = "SuperAdmin")]
[Route("api/webhooks")]
public sealed class WebhooksController : ApiControllerBase
{
    private readonly IMediator _mediator;

    public WebhooksController(IMediator mediator) => _mediator = mediator;

    [HttpGet]
    public async Task<IActionResult> GetAll(CancellationToken cancellationToken) =>
        ToActionResult(await _mediator.Send(new GetWebhooksQuery(), cancellationToken));

    [HttpPost]
    public async Task<IActionResult> Create(
        [FromBody] CreateWebhookCommand command, CancellationToken cancellationToken) =>
        ToActionResult(await _mediator.Send(command, cancellationToken));

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(
        Guid id, [FromBody] UpdateWebhookRequest request, CancellationToken cancellationToken) =>
        ToActionResult(await _mediator.Send(
            new UpdateWebhookCommand(
                id, request.Name, request.Url, request.Events, request.IsActive, request.EventsCsv),
            cancellationToken));

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken) =>
        ToActionResult(await _mediator.Send(new DeleteWebhookCommand(id), cancellationToken));

    [HttpGet("{id:guid}/deliveries")]
    public async Task<IActionResult> Deliveries(
        Guid id,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 100,
        CancellationToken cancellationToken = default)
    {
        var result = await _mediator.Send(
            new GetWebhookDeliveriesQuery(id, pageNumber, pageSize), cancellationToken);
        return result.IsSuccess ? Ok(result.Value!.Items) : ToActionResult(result);
    }
}
