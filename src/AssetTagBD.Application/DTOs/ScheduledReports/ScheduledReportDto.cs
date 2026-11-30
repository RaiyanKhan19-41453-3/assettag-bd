using AssetTagBD.Domain.Entities;

namespace AssetTagBD.Application.DTOs.ScheduledReports;

public sealed record ScheduledReportDto(
    Guid Id,
    string Name,
    string ReportType,
    Guid? CampaignId,
    string Format,
    string RecipientsCsv,
    int IntervalDays,
    DateTime NextRunAt,
    bool IsActive,
    DateTime? LastRunAt = null,
    string? LastError = null)
{
    public static ScheduledReportDto FromEntity(ScheduledReport report) => new(
        report.Id, report.Name, report.ReportType, report.CampaignId, report.Format,
        report.RecipientsCsv, report.IntervalDays, report.NextRunAt, report.IsActive,
        report.LastRunAt, report.LastError);
}
