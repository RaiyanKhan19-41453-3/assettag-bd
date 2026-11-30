using AssetTagBD.Application.Common.Interfaces;
using AssetTagBD.Application.Common.Models;
using AssetTagBD.Application.Features.AuditCampaigns;
using AssetTagBD.Domain.Enums;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AssetTagBD.API.Controllers;

[ApiController]
[Authorize(Roles = "SuperAdmin,ITManager")]
[Route("api/audit-campaigns")]
public sealed class AuditCampaignsController : ApiControllerBase
{
    private readonly IMediator _mediator;
    private readonly IReportWriter _reportWriter;

    public AuditCampaignsController(IMediator mediator, IReportWriter reportWriter)
    {
        _mediator = mediator;
        _reportWriter = reportWriter;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll(CancellationToken cancellationToken) =>
        ToActionResult(await _mediator.Send(new GetAllAuditCampaignsQuery(), cancellationToken));

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken) =>
        ToActionResult(await _mediator.Send(new GetAuditCampaignByIdQuery(id), cancellationToken));

    [HttpPost]
    public async Task<IActionResult> Create(
        [FromBody] CreateAuditCampaignCommand command, CancellationToken cancellationToken) =>
        ToActionResult(await _mediator.Send(command, cancellationToken));

    [HttpPost("{id:guid}/start")]
    public async Task<IActionResult> Start(Guid id, CancellationToken cancellationToken) =>
        ToActionResult(await _mediator.Send(new StartAuditCampaignCommand(id), cancellationToken));

    [HttpPost("{id:guid}/complete")]
    public async Task<IActionResult> Complete(Guid id, CancellationToken cancellationToken) =>
        ToActionResult(await _mediator.Send(new CompleteAuditCampaignCommand(id), cancellationToken));

    [HttpPost("{id:guid}/count")]
    public async Task<IActionResult> Count(
        Guid id, [FromBody] RecordAuditCountCommand command, CancellationToken cancellationToken) =>
        ToActionResult(await _mediator.Send(command with { CampaignId = id }, cancellationToken));

    [HttpGet("{id:guid}/report")]
    public async Task<IActionResult> Report(
        Guid id, [FromQuery] string? format = null, CancellationToken cancellationToken = default)
    {
        if (!ReportFileHelper.TryNormalize(format, out var normalized))
        {
            return ToErrorResult(AppErrors.BadRequest("format must be xlsx or csv"));
        }

        var result = await _mediator.Send(new GetAuditCampaignReportQuery(id), cancellationToken);
        return result.IsSuccess
            ? ReportFileHelper.Build(_reportWriter, result.Value!, normalized, $"campaign-{id}")
            : ToActionResult(result);
    }
}
