using AssetTagBD.Application.Features.Kiosk;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AssetTagBD.API.Controllers;

[ApiController]
[Authorize(Roles = "SuperAdmin,ITManager")]
[Route("api/kiosk")]
public sealed class KioskController : ApiControllerBase
{
    private readonly IMediator _mediator;

    public KioskController(IMediator mediator) => _mediator = mediator;

    [HttpPost("checkout")]
    public async Task<IActionResult> Checkout(
        [FromBody] CheckoutKioskAssetCommand command, CancellationToken cancellationToken) =>
        ToActionResult(await _mediator.Send(command, cancellationToken));

    [HttpGet("transactions")]
    public async Task<IActionResult> Transactions(CancellationToken cancellationToken) =>
        ToActionResult(await _mediator.Send(new GetKioskTransactionsQuery(), cancellationToken));

    [HttpPost("{id:guid}/return")]
    public async Task<IActionResult> Return(Guid id, CancellationToken cancellationToken) =>
        ToActionResult(await _mediator.Send(new ReturnKioskAssetCommand(id), cancellationToken));
}
