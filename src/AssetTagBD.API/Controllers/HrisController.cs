using AssetTagBD.Application.Features.Hris;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AssetTagBD.API.Controllers;

[ApiController]
[Authorize(Roles = "SuperAdmin")]
[Route("api/integrations/hris")]
public sealed class HrisController : ApiControllerBase
{
    private readonly IMediator _mediator;

    public HrisController(IMediator mediator) => _mediator = mediator;

    [HttpPost("sync")]
    public async Task<IActionResult> Sync(
        [FromBody] HrisSyncCommand command, CancellationToken cancellationToken) =>
        ToActionResult(await _mediator.Send(command, cancellationToken));

    [HttpGet("runs")]
    public async Task<IActionResult> Runs(CancellationToken cancellationToken) =>
        ToActionResult(await _mediator.Send(new GetHrisSyncRunsQuery(), cancellationToken));
}
