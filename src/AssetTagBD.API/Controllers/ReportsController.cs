using AssetTagBD.Application.Common.Interfaces;
using AssetTagBD.Application.Common.Models;
using AssetTagBD.Application.Features.AuditCampaigns;
using AssetTagBD.Application.Features.Reports;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AssetTagBD.API.Controllers;

[ApiController]
[Authorize(Roles = "SuperAdmin,ITManager")]
[Route("api/reports")]
public sealed class ReportsController : ApiControllerBase
{
    private readonly IMediator _mediator;
    private readonly IReportWriter _reportWriter;

    public ReportsController(IMediator mediator, IReportWriter reportWriter)
    {
        _mediator = mediator;
        _reportWriter = reportWriter;
    }

    [HttpGet("assets")]
    public Task<IActionResult> Assets(
        string? format = null, CancellationToken cancellationToken = default) =>
        Build(() => _mediator.Send(new GetAssetsReportQuery(), cancellationToken), format, "assets");

    [HttpGet("audit")]
    public Task<IActionResult> Audit(
        string? format = null, CancellationToken cancellationToken = default) =>
        Build(() => _mediator.Send(new GetAuditReportQuery(), cancellationToken), format, "audit-trail");

    [HttpGet("campaigns/{id:guid}")]
    public Task<IActionResult> Campaign(
        Guid id, string? format = null, CancellationToken cancellationToken = default) =>
        Build(() => _mediator.Send(new GetAuditCampaignReportQuery(id), cancellationToken),
            format, $"campaign-{id}");

    private async Task<IActionResult> Build(
        Func<Task<Result<ReportTable>>> query, string? format, string fileName)
    {
        if (!ReportFileHelper.TryNormalize(format, out var normalized))
        {
            return ToErrorResult(AppErrors.BadRequest("format must be xlsx or csv"));
        }

        var result = await query();
        return result.IsSuccess
            ? ReportFileHelper.Build(_reportWriter, result.Value!, normalized, fileName)
            : ToActionResult(result);
    }
}
