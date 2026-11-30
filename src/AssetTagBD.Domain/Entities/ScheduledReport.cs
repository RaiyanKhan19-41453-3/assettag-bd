using AssetTagBD.Domain.Common;

namespace AssetTagBD.Domain.Entities;

/// <summary>A recurring report delivered by email to a list of recipients.</summary>
public sealed class ScheduledReport : BaseEntity
{
    public Guid TenantId { get; set; }
    public string Name { get; set; } = string.Empty;
    /// <summary>assets | audit | campaign</summary>
    public string ReportType { get; set; } = "assets";
    public Guid? CampaignId { get; set; }
    /// <summary>xlsx | csv</summary>
    public string Format { get; set; } = "xlsx";
    public string RecipientsCsv { get; set; } = string.Empty;
    public int IntervalDays { get; set; } = 7;
    public DateTime NextRunAt { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime? LastRunAt { get; set; }
    public string? LastError { get; set; }
    public Guid CreatedByUserId { get; set; }
}
