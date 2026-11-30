using AssetTagBD.Application.Features.Platform;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AssetTagBD.API.Controllers;

[ApiController]
[Authorize(Roles = "SuperAdmin")]
[Route("api/admin")]
public sealed class AdminController : ApiControllerBase
{
    private readonly IMediator _mediator;

    public AdminController(IMediator mediator) => _mediator = mediator;

    [HttpGet("plan")]
    public async Task<IActionResult> GetPlan(CancellationToken cancellationToken) =>
        ToActionResult(await _mediator.Send(new GetTenantPlanQuery(), cancellationToken));

    [HttpPut("plan")]
    public async Task<IActionResult> UpdatePlan(
        [FromBody] UpdateTenantPlanCommand command, CancellationToken cancellationToken) =>
        ToActionResult(await _mediator.Send(command, cancellationToken));

    [HttpGet("branding")]
    public async Task<IActionResult> GetBranding(CancellationToken cancellationToken) =>
        ToActionResult(await _mediator.Send(new GetTenantBrandingQuery(), cancellationToken));

    [HttpPut("branding")]
    public async Task<IActionResult> UpdateBranding(
        [FromBody] UpdateTenantBrandingCommand command, CancellationToken cancellationToken) =>
        ToActionResult(await _mediator.Send(command, cancellationToken));
}
