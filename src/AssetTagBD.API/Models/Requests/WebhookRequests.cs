namespace AssetTagBD.API.Models.Requests;

public sealed record UpdateWebhookRequest(
    string Name,
    string Url,
    string? EventsCsv,
    bool IsActive,
    IReadOnlyList<string>? Events = null);
