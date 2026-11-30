using AssetTagBD.Domain.Enums;

namespace AssetTagBD.Application.DTOs.Notifications;

public sealed record NotificationDto(
    Guid Id,
    Guid? UserId,
    string Title,
    string Body,
    NotificationType Type,
    bool IsRead,
    DateTime CreatedAt,
    string? EntityType,
    Guid? EntityId);

public sealed record UnreadCountDto(int Count, int UnreadCount);
