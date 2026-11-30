namespace AssetTagBD.Application.DTOs.Dashboard;

public sealed record DashboardAlertDto(
    string Id,
    string Type,
    string Title,
    string? Message,
    string Severity,
    Guid? AssetId,
    DateTime? DueDate,
    DateTime CreatedAt);
