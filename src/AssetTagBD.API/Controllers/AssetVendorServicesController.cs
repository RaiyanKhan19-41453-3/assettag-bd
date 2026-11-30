using AssetTagBD.Application.Features.VendorServices;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AssetTagBD.API.Controllers;

/// <summary>Vendor-facing records attached to an asset. Reads are open to any
/// authenticated user; writes stay with manager roles.</summary>
[ApiController]
[Authorize]
[Route("api/assets/{assetId:guid}")]
public sealed class AssetVendorServicesController : ApiControllerBase
{
    private readonly IMediator _mediator;

    public AssetVendorServicesController(IMediator mediator) => _mediator = mediator;

    // --- Warranty claims -----------------------------------------------------

    [HttpGet("warranty-claims")]
    public async Task<IActionResult> GetClaims(Guid assetId, CancellationToken cancellationToken) =>
        ToActionResult(await _mediator.Send(new GetWarrantyClaimsQuery(assetId), cancellationToken));

    [HttpPost("warranty-claims")]
    [Authorize(Roles = "SuperAdmin,ITManager")]
    public async Task<IActionResult> CreateClaim(
        Guid assetId, [FromBody] CreateWarrantyClaimCommand command, CancellationToken cancellationToken) =>
        ToActionResult(await _mediator.Send(command with { AssetId = assetId }, cancellationToken));

    [HttpPut("warranty-claims/{id:guid}")]
    [Authorize(Roles = "SuperAdmin,ITManager")]
    public async Task<IActionResult> UpdateClaim(
        Guid assetId, Guid id, [FromBody] UpdateWarrantyClaimCommand command,
        CancellationToken cancellationToken) =>
        ToActionResult(await _mediator.Send(
            command with { Id = id, AssetId = assetId }, cancellationToken));

    [HttpDelete("warranty-claims/{id:guid}")]
    [Authorize(Roles = "SuperAdmin,ITManager")]
    public async Task<IActionResult> DeleteClaim(
        Guid assetId, Guid id, CancellationToken cancellationToken) =>
        ToActionResult(await _mediator.Send(
            new DeleteWarrantyClaimCommand(assetId, id), cancellationToken));

    // --- Repairs -------------------------------------------------------------

    [HttpGet("repairs")]
    public async Task<IActionResult> GetRepairs(Guid assetId, CancellationToken cancellationToken) =>
        ToActionResult(await _mediator.Send(new GetRepairRecordsQuery(assetId), cancellationToken));

    [HttpPost("repairs")]
    [Authorize(Roles = "SuperAdmin,ITManager")]
    public async Task<IActionResult> CreateRepair(
        Guid assetId, [FromBody] CreateRepairRecordCommand command, CancellationToken cancellationToken) =>
        ToActionResult(await _mediator.Send(command with { AssetId = assetId }, cancellationToken));

    [HttpPut("repairs/{id:guid}")]
    [Authorize(Roles = "SuperAdmin,ITManager")]
    public async Task<IActionResult> UpdateRepair(
        Guid assetId, Guid id, [FromBody] UpdateRepairRecordCommand command,
        CancellationToken cancellationToken) =>
        ToActionResult(await _mediator.Send(
            command with { Id = id, AssetId = assetId }, cancellationToken));

    [HttpDelete("repairs/{id:guid}")]
    [Authorize(Roles = "SuperAdmin,ITManager")]
    public async Task<IActionResult> DeleteRepair(
        Guid assetId, Guid id, CancellationToken cancellationToken) =>
        ToActionResult(await _mediator.Send(
            new DeleteRepairRecordCommand(assetId, id), cancellationToken));
}
