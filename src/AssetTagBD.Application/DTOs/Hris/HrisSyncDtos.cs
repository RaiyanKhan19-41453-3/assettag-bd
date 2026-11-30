using System.Text.Json;
using AssetTagBD.Domain.Entities;

namespace AssetTagBD.Application.DTOs.Hris;

/// <summary>One row of an HRIS export. Invalid rows are reported per row rather
/// than rejecting the whole batch, so a good import is never lost.</summary>
public sealed record HrisSyncUserInput(
    string Email,
    string FullName,
    string? Role = null,
    string? DepartmentName = null,
    bool? Active = true);

public sealed record HrisSyncResultDto(
    Guid Id,
    DateTime StartedAt,
    DateTime? FinishedAt,
    int Created,
    int Updated,
    int Deactivated,
    int Skipped,
    IReadOnlyList<string> Errors,
    string Status)
{
    public static HrisSyncResultDto FromEntity(HrisSyncRun run) => new(
        run.Id, run.StartedAt, run.FinishedAt, run.Created, run.Updated,
        run.Deactivated, run.Skipped, ParseErrors(run.ErrorsJson), run.Status);

    private static IReadOnlyList<string> ParseErrors(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return Array.Empty<string>();
        if (json.StartsWith('['))
        {
            try
            {
                var values = JsonSerializer.Deserialize<string[]>(json);
                if (values is not null) return values;
            }
            catch (JsonException)
            {
                // Fall through: a legacy/truncated value is still useful as text.
            }
        }
        return new[] { json };
    }
}
