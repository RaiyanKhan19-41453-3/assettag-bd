using AssetTagBD.API.Models.Requests;
using AssetTagBD.Application.Features.Assets;
using AssetTagBD.Domain.Enums;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AssetTagBD.API.Controllers;

[ApiController]
[Authorize]
public sealed class AssetsController : ApiControllerBase
{
    private readonly IMediator _mediator;

    public AssetsController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll(
        [FromQuery] AssetCategory? category,
        [FromQuery] AssetStatus? status,
        [FromQuery] string? search,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 12,
        [FromQuery] string? sortBy = null,
        [FromQuery] bool descending = false,
        CancellationToken cancellationToken = default) =>
        ToActionResult(await _mediator.Send(
            new GetAssetsQuery(category, status, search, pageNumber, pageSize, sortBy, descending),
            cancellationToken));

    /// <summary>Batch lookup used by the printable label sheet.</summary>
    [HttpPost("by-tags")]
    public async Task<IActionResult> GetByTags(
        [FromBody] GetAssetsByTagsRequest request,
        CancellationToken cancellationToken) =>
        ToActionResult(await _mediator.Send(new GetAssetsByTagsQuery(request.Tags), cancellationToken));

    /// <summary>Assets currently assigned to the signed-in user.</summary>
    [HttpGet("mine")]
    public async Task<IActionResult> Mine(CancellationToken cancellationToken) =>
        ToActionResult(await _mediator.Send(new GetMyAssetsQuery(), cancellationToken));

    [HttpGet("advanced")]
    public async Task<IActionResult> Advanced(
        [FromQuery] AssetCategory? category,
        [FromQuery] AssetStatus? status,
        [FromQuery] string? search,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 12,
        [FromQuery] string? sortBy = null,
        [FromQuery] bool descending = false,
        [FromQuery] Guid? locationId = null,
        [FromQuery] Guid? departmentId = null,
        [FromQuery] Guid? vendorId = null,
        [FromQuery] decimal? minCost = null,
        [FromQuery] decimal? maxCost = null,
        CancellationToken cancellationToken = default) =>
        ToActionResult(await _mediator.Send(
            new GetAssetsQuery(
                category, status, search, pageNumber, pageSize, sortBy, descending,
                locationId, departmentId, vendorId, minCost, maxCost),
            cancellationToken));

    [HttpGet("tag/{tag}")]
    public async Task<IActionResult> GetByTag(string tag, CancellationToken cancellationToken) =>
        ToActionResult(await _mediator.Send(new GetAssetByTagQuery(tag), cancellationToken));

    /// <summary>Groups of assets sharing a non-empty tag or serial number.</summary>
    [HttpGet("duplicates")]
    [Authorize(Roles = "SuperAdmin,ITManager")]
    public async Task<IActionResult> Duplicates(CancellationToken cancellationToken) =>
        ToActionResult(await _mediator.Send(new GetDuplicateAssetsQuery(), cancellationToken));

    [HttpPost("bulk/update")]
    [Authorize(Roles = "SuperAdmin,ITManager")]
    public async Task<IActionResult> BulkUpdate(
        [FromBody] BulkUpdateAssetsCommand command, CancellationToken cancellationToken) =>
        ToActionResult(await _mediator.Send(command, cancellationToken));

    [HttpPost("bulk/assign")]
    [Authorize(Roles = "SuperAdmin,ITManager")]
    public async Task<IActionResult> BulkAssign(
        [FromBody] BulkAssignAssetsCommand command, CancellationToken cancellationToken) =>
        ToActionResult(await _mediator.Send(command, cancellationToken));

    [HttpPost("bulk/delete")]
    [Authorize(Roles = "SuperAdmin")]
    public async Task<IActionResult> BulkDelete(
        [FromBody] BulkDeleteAssetsCommand command, CancellationToken cancellationToken) =>
        ToActionResult(await _mediator.Send(command, cancellationToken));

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken) =>
        ToActionResult(await _mediator.Send(new GetAssetByIdQuery(id), cancellationToken));

    [HttpPost]
    [Authorize(Roles = "SuperAdmin,ITManager")]
    public async Task<IActionResult> Create(
        [FromBody] CreateAssetApiRequest request, CancellationToken cancellationToken) =>
        ToActionResult(await _mediator.Send(
            new CreateAssetCommand(
                request.AssetTag,
                request.Name,
                request.Category,
                request.SerialNumber,
                request.PurchaseDate,
                request.WarrantyExpiryDate,
                CustomFieldValuesParser.Parse(request.CustomFieldValues),
                request.PurchaseCost,
                request.VendorId,
                request.LocationId,
                request.DepartmentId,
                request.Barcode,
                request.UsefulLifeMonths),
            cancellationToken));

    /// <summary>Bulk import from an .xlsx spreadsheet (see README for the column format).</summary>
    [HttpPost("import")]
    [Authorize(Roles = "SuperAdmin,ITManager")]
    [Consumes("multipart/form-data")]
    public async Task<IActionResult> Import([FromForm] IFormFile? file, CancellationToken cancellationToken)
    {
        if (file is null || file.Length == 0)
        {
            return BadRequest(new { error = "Please choose a spreadsheet file." });
        }

        using var stream = new MemoryStream();
        await file.CopyToAsync(stream, cancellationToken);
        return ToActionResult(await _mediator.Send(
            new ImportAssetsCommand(stream.ToArray(), file.FileName), cancellationToken));
    }

    [HttpPut("{id:guid}")]
    [Authorize(Roles = "SuperAdmin,ITManager")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateAssetApiRequest request, CancellationToken cancellationToken) =>
        ToActionResult(await _mediator.Send(
            new UpdateAssetCommand(
                id,
                request.Name,
                request.Category,
                request.SerialNumber,
                request.PurchaseDate,
                request.WarrantyExpiryDate,
                request.Status,
                CustomFieldValuesParser.Parse(request.CustomFieldValues),
                request.PurchaseCost,
                request.VendorId,
                request.LocationId,
                request.DepartmentId,
                request.Barcode,
                request.UsefulLifeMonths),
            cancellationToken));

    [HttpPost("{id:guid}/transfer")]
    [Authorize(Roles = "SuperAdmin,ITManager")]
    public async Task<IActionResult> Transfer(
        Guid id, [FromBody] TransferAssetRequest request, CancellationToken cancellationToken) =>
        ToActionResult(await _mediator.Send(
            new TransferAssetCommand(
                id, request.ToUserId, request.ConditionNotes,
                request.SignatureDataUrl, request.DueDate),
            cancellationToken));

    [HttpPost("{id:guid}/dispose")]
    [Authorize(Roles = "SuperAdmin")]
    public async Task<IActionResult> Dispose(
        Guid id, [FromBody] DisposeAssetRequest request, CancellationToken cancellationToken) =>
        ToActionResult(await _mediator.Send(
            new DisposeAssetCommand(id, request.Reason, request.DisposedAt), cancellationToken));

    [HttpDelete("{id:guid}")]
    [Authorize(Roles = "SuperAdmin")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken) =>
        ToActionResult(await _mediator.Send(new DeleteAssetCommand(id), cancellationToken));
}
