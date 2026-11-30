namespace AssetTagBD.Application.DTOs.Kiosk;

/// <summary>Printable receipt returned immediately after a supervised checkout.</summary>
public sealed record KioskCheckoutResultDto(
    Guid TransactionId,
    string AssetTag,
    string AssetName,
    string UserName,
    DateTime CheckedOutAt,
    string PrintableHtml);

public sealed record KioskTransactionDto(
    Guid Id,
    Guid AssetId,
    string AssetTag,
    string AssetName,
    Guid UserId,
    string UserName,
    string? PhotoDataUrl,
    string? Notes,
    DateTime CheckedOutAt,
    DateTime? ReturnedAt);
