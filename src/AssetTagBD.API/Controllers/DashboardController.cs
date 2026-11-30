using AssetTagBD.Application.Features.Dashboard;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AssetTagBD.API.Controllers;

[ApiController]
public sealed class DashboardController : ApiControllerBase
{
    private readonly IMediator _mediator;

    public DashboardController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpGet("summary")]
    [Authorize(Roles = "SuperAdmin,ITManager")]
    public async Task<IActionResult> Summary(CancellationToken cancellationToken) =>
        ToActionResult(await _mediator.Send(new GetDashboardSummaryQuery(), cancellationToken));

    [HttpGet("alerts")]
    [Authorize(Roles = "SuperAdmin,ITManager")]
    public async Task<IActionResult> Alerts(CancellationToken cancellationToken) =>
        ToActionResult(await _mediator.Send(new GetAlertsQuery(), cancellationToken));

    /// <summary>Available to every authenticated user, including employees.</summary>
    [HttpGet("trends")]
    [Authorize]
    public async Task<IActionResult> Trends(
        [FromQuery] int months = 6, CancellationToken cancellationToken = default) =>
        ToActionResult(await _mediator.Send(new GetDashboardTrendsQuery(months), cancellationToken));
}
