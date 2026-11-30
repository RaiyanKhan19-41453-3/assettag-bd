namespace AssetTagBD.API.Models.Requests;

public sealed record UpdateMaintenanceScheduleRequest(
    string Title, int IntervalDays, DateTime NextDueDate, bool IsActive);
