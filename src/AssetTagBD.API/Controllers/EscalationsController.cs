using AssetTagBD.Application.Features.Escalations;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AssetTagBD.API.Controllers;

[ApiController]
[Authorize(Roles = "SuperAdmin,ITManager")]
[Route("api/escalations")]
public sealed class EscalationsController : ApiControllerBase
{
    private readonly IMediator _mediator;

    public EscalationsController(IMediator mediator) => _mediator = mediator;

    [HttpGet]
    public async Task<IActionResult> GetAll(CancellationToken cancellationToken) =>
        ToActionResult(await _mediator.Send(new GetEscalationsQuery(), cancellationToken));
}
