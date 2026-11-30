using AssetTagBD.Application.Features.ScheduledReports;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AssetTagBD.API.Controllers;

[ApiController]
[Authorize(Roles = "SuperAdmin,ITManager")]
[Route("api/scheduled-reports")]
public sealed class ScheduledReportsController : ApiControllerBase
{
    private readonly IMediator _mediator;

    public ScheduledReportsController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll(CancellationToken cancellationToken) =>
        ToActionResult(await _mediator.Send(new GetScheduledReportsQuery(), cancellationToken));

    [HttpPost]
    public async Task<IActionResult> Create(
        [FromBody] CreateScheduledReportCommand request, CancellationToken cancellationToken) =>
        ToActionResult(await _mediator.Send(request, cancellationToken));

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(
        Guid id, [FromBody] UpdateScheduledReportCommand request, CancellationToken cancellationToken) =>
        ToActionResult(await _mediator.Send(request with { Id = id }, cancellationToken));

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken) =>
        ToActionResult(await _mediator.Send(new DeleteScheduledReportCommand(id), cancellationToken));
}
