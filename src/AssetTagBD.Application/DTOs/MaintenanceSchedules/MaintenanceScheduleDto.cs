using AssetTagBD.Domain.Entities;

namespace AssetTagBD.Application.DTOs.MaintenanceSchedules;

public sealed record MaintenanceScheduleDto(
    Guid Id,
    Guid AssetId,
    string Title,
    int IntervalDays,
    DateTime NextDueDate,
    bool IsActive,
    DateTime? LastGeneratedAt,
    string? AssetTag = null,
    string? AssetName = null)
{
    public static MaintenanceScheduleDto FromEntity(
        MaintenanceSchedule schedule, string? assetTag = null, string? assetName = null) => new(
        schedule.Id, schedule.AssetId, schedule.Title, schedule.IntervalDays,
        schedule.NextDueDate, schedule.IsActive, schedule.LastGeneratedAt, assetTag, assetName);
}
