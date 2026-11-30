using AssetTagBD.Domain.Entities;

namespace AssetTagBD.Application.DTOs.Integrations;

public sealed record ApiKeyDto(
    Guid Id,
    string Name,
    string Prefix,
    Guid CreatedByUserId,
    DateTime CreatedAt,
    DateTime? RevokedAt,
    DateTime? LastUsedAt)
{
    public static ApiKeyDto FromEntity(ApiKey key) => new(
        key.Id, key.Name, key.Prefix, key.CreatedByUserId, key.CreatedAt, key.RevokedAt, key.LastUsedAt);
}

/// <summary>Flat API key response: the raw key is present only at creation.</summary>
public sealed record ApiKeyResultDto(
    Guid Id,
    string Name,
    string Prefix,
    Guid CreatedByUserId,
    DateTime CreatedAt,
    DateTime? RevokedAt,
    DateTime? LastUsedAt,
    string Key)
{
    public static ApiKeyResultDto FromEntity(ApiKey key, string rawKey) => new(
        key.Id, key.Name, key.Prefix, key.CreatedByUserId, key.CreatedAt,
        key.RevokedAt, key.LastUsedAt, rawKey);
}

public sealed record WebhookDto(
    Guid Id,
    string Name,
    string Url,
    string EventsCsv,
    bool IsActive,
    DateTime? CreatedAt = null,
    string? Secret = null)
{
    public static WebhookDto FromEntity(Webhook webhook, string? secret = null) => new(
        webhook.Id, webhook.Name, webhook.Url, webhook.EventsCsv, webhook.IsActive, null, secret);
}

public sealed record WebhookDeliveryDto(
    Guid Id,
    Guid WebhookId,
    string EventType,
    string PayloadJson,
    int? StatusCode,
    bool Success,
    DateTime AttemptedAt)
{
    public static WebhookDeliveryDto FromEntity(WebhookDelivery delivery) => new(
        delivery.Id, delivery.WebhookId, delivery.EventType, delivery.PayloadJson,
        delivery.StatusCode, delivery.Success, delivery.AttemptedAt);
}
