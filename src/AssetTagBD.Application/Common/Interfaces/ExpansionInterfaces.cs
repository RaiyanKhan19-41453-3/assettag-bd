using AssetTagBD.Application.Common.Models;
using AssetTagBD.Application.DTOs.Assets;
using AssetTagBD.Domain.Entities;
using AssetTagBD.Domain.Enums;

namespace AssetTagBD.Application.Common.Interfaces;

/// <summary>
/// Worker threads have no HTTP claims. A scoped worker sets this explicitly so
/// global query filters and audit writes resolve to a real tenant instead of null.
/// </summary>
public interface ITenantOverride
{
    Guid? TenantId { get; }
    void Set(Guid? tenantId);
}

public interface ILocationRepository : IRepository<Location>
{
    Task<bool> NameExistsAsync(string name, Guid? exceptId, CancellationToken cancellationToken = default);
}

public interface IDepartmentRepository : IRepository<Department>
{
    Task<bool> NameExistsAsync(string name, Guid? exceptId, CancellationToken cancellationToken = default);
}

public interface IVendorRepository : IRepository<Vendor>
{
    Task<bool> NameExistsAsync(string name, Guid? exceptId, CancellationToken cancellationToken = default);
}

public interface ICustomFieldRepository : IRepository<CustomFieldDefinition>
{
    Task<IReadOnlyList<CustomFieldDefinition>> GetForCategoryAsync(
        AssetCategory? category, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AssetCustomFieldValue>> GetValuesAsync(
        Guid assetId, CancellationToken cancellationToken = default);
    Task ReplaceValuesAsync(
        Guid assetId, IEnumerable<AssetCustomFieldValue> values, CancellationToken cancellationToken = default);
    Task<bool> KeyExistsAsync(string key, Guid? exceptId, CancellationToken cancellationToken = default);
}

public interface IAssetFileRepository : IRepository<AssetFile>
{
    Task<IReadOnlyList<AssetFile>> GetForAssetAsync(Guid assetId, CancellationToken cancellationToken = default);
}

public interface IAuditCampaignRepository : IRepository<AuditCampaign>
{
    Task<PagedResult<AuditCampaign>> SearchAsync(int pageNumber, int pageSize, CancellationToken cancellationToken = default);
}

public interface IAuditCampaignItemRepository : IRepository<AuditCampaignItem>
{
    Task<AuditCampaignItem?> GetAsync(Guid campaignId, Guid assetId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AuditCampaignItem>> GetForCampaignAsync(Guid campaignId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AuditCampaignItem>> GetDiscrepanciesAsync(Guid campaignId, CancellationToken cancellationToken = default);
}

public interface INotificationRepository : IRepository<Notification>
{
    Task<IReadOnlyList<Notification>> GetForUserAsync(Guid? userId, int take, CancellationToken cancellationToken = default);
    Task<PagedResult<Notification>> SearchAsync(
        Guid? userId, int pageNumber, int pageSize, CancellationToken cancellationToken = default);
    Task<int> CountUnreadAsync(Guid? userId, CancellationToken cancellationToken = default);
    Task<bool> TryMarkReadAsync(Guid id, Guid? userId, CancellationToken cancellationToken = default);
    Task<int> MarkAllReadAsync(Guid? userId, CancellationToken cancellationToken = default);
}

public interface IAssetRequestRepository : IRepository<AssetRequest>
{
    Task<PagedResult<AssetRequest>> SearchAsync(
        AssetRequestStatus? status, int pageNumber, int pageSize,
        Guid? requestedByUserId = null, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AssetRequest>> GetAllForUserAsync(
        Guid? requestedByUserId, CancellationToken cancellationToken = default);
}

public interface IMaintenanceScheduleRepository : IRepository<MaintenanceSchedule>
{
    Task<IReadOnlyList<MaintenanceSchedule>> GetDueAsync(DateTime asOf, CancellationToken cancellationToken = default);
}

public interface IApiKeyRepository : IRepository<ApiKey>
{
    Task<ApiKey?> GetByHashAsync(string hash, CancellationToken cancellationToken = default);
}

public interface IWebhookRepository : IRepository<Webhook>
{
    Task<IReadOnlyList<Webhook>> GetActiveForEventAsync(string eventType, CancellationToken cancellationToken = default);
}

public interface IWebhookDeliveryRepository : IRepository<WebhookDelivery>
{
    Task<PagedResult<WebhookDelivery>> SearchAsync(
        Guid webhookId, int pageNumber, int pageSize, CancellationToken cancellationToken = default);
}

public interface ISavedViewRepository : IRepository<SavedView>
{
    Task<IReadOnlyList<SavedView>> GetForUserAsync(Guid userId, CancellationToken cancellationToken = default);
}

public interface IOutboxRepository : IRepository<OutboxMessage>
{
    Task<IReadOnlyList<OutboxMessage>> GetPendingAsync(int take, CancellationToken cancellationToken = default);
}

/// <summary>Read queries needed by reporting, alerts and advanced search.</summary>
public interface IAssetExpansionRepository : IRepository<Asset>
{
    Task<PagedResult<Asset>> AdvancedSearchAsync(
        string? search, AssetCategory? category, AssetStatus? status,
        Guid? locationId, Guid? departmentId, Guid? vendorId,
        decimal? minCost, decimal? maxCost,
        int pageNumber, int pageSize, string? sortBy, bool descending,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Asset>> GetAllForExportAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Asset>> GetExpiringWarrantiesAsync(
        DateTime from, DateTime to, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Assignment>> GetDueAssignmentsAsync(
        DateTime asOf, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<MaintenanceLog>> GetDueMaintenanceAsync(
        DateTime asOf, CancellationToken cancellationToken = default);
}

/// <summary>Agnostic tabular report — the Infrastructure writer turns it into XLSX or CSV.</summary>
public sealed record ReportTable(
    string SheetName,
    IReadOnlyList<string> Headers,
    IReadOnlyList<IReadOnlyList<string>> Rows);

public interface IReportWriter
{
    byte[] ToXlsx(ReportTable table);
    byte[] ToCsv(ReportTable table);
}

public interface ITotpService
{
    string GenerateSecret();
    string BuildProvisioningUri(string email, string secret);
    bool Verify(string secret, string code);
}

public interface IWebhookSigner
{
    string Sign(string payload, string secret);
}

/// <summary>S3-compatible object storage (MinIO). Keys are tenant-scoped and
/// opaque to callers — the database stores the key, never the bytes.</summary>
public interface IObjectStorage
{
    Task EnsureBucketAsync(CancellationToken cancellationToken = default);
    Task PutAsync(string key, Stream content, string contentType, CancellationToken cancellationToken = default);
    Task<Stream> OpenReadAsync(string key, CancellationToken cancellationToken = default);
    Task DeleteAsync(string key, CancellationToken cancellationToken = default);
    string GetPresignedUrl(string key, TimeSpan expiresIn);
}

/// <summary>Streams uploads through ClamAV before anything is persisted.</summary>
public interface IFileScanner
{
    Task<bool> IsCleanAsync(Stream content, CancellationToken cancellationToken = default);
}

/// <summary>Enqueues side effects in the same transaction as the command.</summary>
public interface IOutboxWriter
{
    Task EnqueueAsync(string eventType, object payload, CancellationToken cancellationToken = default);
}

/// <summary>Recurring reports processed by the background sweep.</summary>
public interface IScheduledReportRepository : IRepository<ScheduledReport>
{
    Task<IReadOnlyList<ScheduledReport>> GetDueAsync(
        DateTime asOf, CancellationToken cancellationToken = default);
}

// --- SLA, delegation, HRIS and vendor-service expansion -----------------------

public interface IEscalationPolicyRepository : IRepository<EscalationPolicy>
{
    Task<IReadOnlyList<EscalationPolicy>> GetActiveAsync(CancellationToken cancellationToken = default);
}

public interface IDelegationRepository : IRepository<Delegation>
{
    /// <summary>The active stand-in for a user at a point in time, if any.</summary>
    Task<Delegation?> GetActiveForUserAsync(
        Guid fromUserId, DateTime asOf, CancellationToken cancellationToken = default);
}

public interface IEscalationRecordRepository : IRepository<EscalationRecord>
{
    Task<bool> ExistsAsync(
        string entityType, Guid entityId, string level, CancellationToken cancellationToken = default);
}

public interface IHrisSyncRunRepository : IRepository<HrisSyncRun>;

public interface IWarrantyClaimRepository : IRepository<WarrantyClaim>
{
    Task<IReadOnlyList<WarrantyClaim>> GetForAssetAsync(
        Guid assetId, CancellationToken cancellationToken = default);

    Task<bool> ClaimNumberExistsAsync(
        string claimNumber, Guid? exceptId, CancellationToken cancellationToken = default);
}

public interface IRepairRecordRepository : IRepository<RepairRecord>
{
    Task<IReadOnlyList<RepairRecord>> GetForAssetAsync(
        Guid assetId, CancellationToken cancellationToken = default);
}

// --- Kiosk, bulk operations, privacy and commercial platform settings --------

public interface IKioskTransactionRepository : IRepository<KioskTransaction>
{
    /// <summary>Read model with asset and user names resolved for the receipt list.</summary>
    Task<IReadOnlyList<KioskTransaction>> GetWithDetailsAsync(
        CancellationToken cancellationToken = default);

    /// <summary>Tracked read for the return workflow.</summary>
    Task<KioskTransaction?> GetWithDetailsByIdAsync(
        Guid id, CancellationToken cancellationToken = default);
}

public interface IDuplicateAssetRepository
{
    Task<IReadOnlyList<DuplicateGroupDto>> GetDuplicatesAsync(
        CancellationToken cancellationToken = default);
}

public interface IRetentionPolicyRepository : IRepository<RetentionPolicy>
{
    Task<RetentionPolicy?> GetByEntityTypeAsync(
        string entityType, CancellationToken cancellationToken = default);
}

public interface ITenantPlanRepository : IRepository<TenantPlan>
{
    /// <summary>No-tracking read; callers fall back to the Starter defaults when null.</summary>
    Task<TenantPlan?> GetCurrentAsync(CancellationToken cancellationToken = default);
}

public interface ITenantBrandingRepository : IRepository<TenantBranding>
{
    Task<TenantBranding?> GetCurrentAsync(CancellationToken cancellationToken = default);
}

/// <summary>Tenant-filtered reads used to assemble a personal-data export.</summary>
public interface IPrivacyDataRepository
{
    Task<IReadOnlyList<Assignment>> GetAssignmentsForUserAsync(
        Guid userId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AssetRequest>> GetRequestsForUserAsync(
        Guid userId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AuditEntry>> GetAuditEntriesForUserAsync(
        Guid userId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AssetFile>> GetFilesForUserAsync(
        Guid userId, CancellationToken cancellationToken = default);
}
