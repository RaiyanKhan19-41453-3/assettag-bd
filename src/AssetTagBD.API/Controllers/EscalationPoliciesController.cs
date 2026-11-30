using AssetTagBD.Application.Features.Escalations;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AssetTagBD.API.Controllers;

[ApiController]
[Authorize(Roles = "SuperAdmin,ITManager")]
[Route("api/escalation-policies")]
public sealed class EscalationPoliciesController : ApiControllerBase
{
    private readonly IMediator _mediator;

    public EscalationPoliciesController(IMediator mediator) => _mediator = mediator;

    [HttpGet]
    public async Task<IActionResult> GetAll(CancellationToken cancellationToken) =>
        ToActionResult(await _mediator.Send(new GetEscalationPoliciesQuery(), cancellationToken));

    [HttpPost]
    public async Task<IActionResult> Create(
        [FromBody] CreateEscalationPolicyCommand command, CancellationToken cancellationToken) =>
        ToActionResult(await _mediator.Send(command, cancellationToken));

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken) =>
        ToActionResult(await _mediator.Send(new DeleteEscalationPolicyCommand(id), cancellationToken));
}
