using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using AssetTagBD.Application.Features.Privacy;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AssetTagBD.API.Controllers;

[ApiController]
[Authorize(Roles = "SuperAdmin")]
[Route("api/privacy")]
public sealed class PrivacyController : ApiControllerBase
{
    private readonly IMediator _mediator;

    public PrivacyController(IMediator mediator) => _mediator = mediator;

    /// <summary>Downloads a user's personal data as a JSON document. The file is
    /// generated from tenant-filtered reads, so a foreign email yields 404.</summary>
    [HttpGet("export")]
    public async Task<IActionResult> Export(
        [FromQuery] string email, CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new ExportUserDataQuery(email), cancellationToken);
        if (result.IsFailure) return ToErrorResult(result.Error);

        var options = new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        };
        options.Converters.Add(new JsonStringEnumConverter());
        var bytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(result.Value, options));
        var fileName = $"privacy-export-{Sanitize(email)}.json";
        return File(bytes, "application/json", fileName);
    }

    [HttpPost("anonymize")]
    public async Task<IActionResult> Anonymize(
        [FromBody] AnonymizeUserCommand command, CancellationToken cancellationToken) =>
        ToActionResult(await _mediator.Send(command, cancellationToken));

    private static string Sanitize(string value)
    {
        var chars = value.Select(character =>
            char.IsLetterOrDigit(character) || character is '@' or '.' or '_' or '-'
                ? character : '_').ToArray();
        var name = new string(chars);
        return name.Length <= 100 ? name : name[..100];
    }
}
