using AssetTagBD.API.Models.Requests;
using AssetTagBD.Application.Features.MaintenanceSchedules;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AssetTagBD.API.Controllers;

[ApiController]
[Authorize(Roles = "SuperAdmin,ITManager")]
[Route("api/maintenance-schedules")]
public sealed class MaintenanceSchedulesController : ApiControllerBase
{
    private readonly IMediator _mediator;

    public MaintenanceSchedulesController(IMediator mediator) => _mediator = mediator;

    [HttpGet]
    public async Task<IActionResult> GetAll(
        [FromQuery] Guid? assetId,
        [FromQuery] bool? isActive,
        CancellationToken cancellationToken = default) =>
        ToActionResult(await _mediator.Send(
            new GetMaintenanceSchedulesQuery(assetId, isActive), cancellationToken));

    [HttpPost]
    public async Task<IActionResult> Create(
        [FromBody] CreateMaintenanceScheduleCommand command, CancellationToken cancellationToken) =>
        ToActionResult(await _mediator.Send(command, cancellationToken));

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(
        Guid id, [FromBody] UpdateMaintenanceScheduleRequest request, CancellationToken cancellationToken) =>
        ToActionResult(await _mediator.Send(
            new UpdateMaintenanceScheduleCommand(
                id, request.Title, request.IntervalDays, request.NextDueDate, request.IsActive),
            cancellationToken));

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken) =>
        ToActionResult(await _mediator.Send(new DeleteMaintenanceScheduleCommand(id), cancellationToken));

    [HttpPost("{id:guid}/generate")]
    public async Task<IActionResult> Generate(Guid id, CancellationToken cancellationToken) =>
        ToActionResult(await _mediator.Send(new GenerateMaintenanceTicketCommand(id), cancellationToken));
}
