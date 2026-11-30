using AssetTagBD.Application.Features.AssetFiles;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AssetTagBD.API.Controllers;

[ApiController]
[Authorize]
[Route("api/assets/{assetId:guid}/files")]
public sealed class AssetFilesController : ApiControllerBase
{
    private readonly IMediator _mediator;

    public AssetFilesController(IMediator mediator) => _mediator = mediator;

    [HttpGet]
    public async Task<IActionResult> GetAll(Guid assetId, CancellationToken cancellationToken) =>
        ToActionResult(await _mediator.Send(new GetAssetFilesQuery(assetId), cancellationToken));

    [HttpGet("{fileId:guid}/download")]
    public async Task<IActionResult> Download(
        Guid assetId, Guid fileId, CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(
            new DownloadAssetFileQuery(assetId, fileId), cancellationToken);
        return result.IsSuccess
            ? File(result.Value!.Content, result.Value.ContentType, result.Value.FileName)
            : ToActionResult(result);
    }

    [HttpPost]
    [Authorize(Roles = "SuperAdmin,ITManager")]
    [Consumes("multipart/form-data")]
    public async Task<IActionResult> Upload(
        Guid assetId, [FromForm] IFormFile? file, CancellationToken cancellationToken)
    {
        if (file is null || file.Length == 0)
        {
            return BadRequest(new { error = "A non-empty file is required." });
        }

        // Stream straight to the scanner and MinIO; no in-memory buffering or
        // application-level byte limit.
        await using var stream = file.OpenReadStream();
        return ToActionResult(await _mediator.Send(
            new UploadAssetFileCommand(assetId, file.FileName, file.ContentType, stream),
            cancellationToken));
    }

    [HttpDelete("{fileId:guid}")]
    [Authorize(Roles = "SuperAdmin,ITManager")]
    public async Task<IActionResult> Delete(
        Guid assetId, Guid fileId, CancellationToken cancellationToken) =>
        ToActionResult(await _mediator.Send(
            new DeleteAssetFileCommand(assetId, fileId), cancellationToken));
}
