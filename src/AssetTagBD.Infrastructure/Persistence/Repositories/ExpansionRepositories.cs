using AssetTagBD.Application.Common.Interfaces;
using AssetTagBD.Application.Common.Models;
using AssetTagBD.Application.DTOs.Assets;
using AssetTagBD.Domain.Entities;
using AssetTagBD.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace AssetTagBD.Infrastructure.Persistence.Repositories;

public sealed class LocationRepository : Repository<Location>, ILocationRepository
{
    public LocationRepository(AppDbContext context) : base(context) { }
    public Task<bool> NameExistsAsync(string name, Guid? exceptId, CancellationToken ct) =>
        Set.AnyAsync(x => x.Name.ToLower() == name.ToLower() && x.Id != exceptId, ct);
}

public sealed class DepartmentRepository : Repository<Department>, IDepartmentRepository
{
    public DepartmentRepository(AppDbContext context) : base(context) { }
    public Task<bool> NameExistsAsync(string name, Guid? exceptId, CancellationToken ct) =>
        Set.AnyAsync(x => x.Name.ToLower() == name.ToLower() && x.Id != exceptId, ct);
}

public sealed class VendorRepository : Repository<Vendor>, IVendorRepository
{
    public VendorRepository(AppDbContext context) : base(context) { }
    public Task<bool> NameExistsAsync(string name, Guid? exceptId, CancellationToken ct) =>
        Set.AnyAsync(x => x.Name.ToLower() == name.ToLower() && x.Id != exceptId, ct);
}

public sealed class CustomFieldRepository : Repository<CustomFieldDefinition>, ICustomFieldRepository
{
    public CustomFieldRepository(AppDbContext context) : base(context) { }

    public async Task<IReadOnlyList<CustomFieldDefinition>> GetForCategoryAsync(
        AssetCategory? category, CancellationToken ct) =>
        await Set.AsNoTracking()
            .Where(x => x.IsActive && (x.Category == null || x.Category == category))
            .OrderBy(x => x.Name).ToListAsync(ct);

    public async Task<IReadOnlyList<AssetCustomFieldValue>> GetValuesAsync(Guid assetId, CancellationToken ct) =>
        await Context.AssetCustomFieldValues.AsNoTracking()
            .Where(x => x.AssetId == assetId).ToListAsync(ct);

    public async Task ReplaceValuesAsync(Guid assetId, IEnumerable<AssetCustomFieldValue> values, CancellationToken ct)
    {
        var existing = await Context.AssetCustomFieldValues
            .Where(x => x.AssetId == assetId).ToListAsync(ct);
        Context.AssetCustomFieldValues.RemoveRange(existing);
        await Context.AssetCustomFieldValues.AddRangeAsync(values, ct);
    }

    public Task<bool> KeyExistsAsync(string key, Guid? exceptId, CancellationToken ct) =>
        Set.AnyAsync(x => x.Key.ToLower() == key.ToLower() && x.Id != exceptId, ct);
}

public sealed class AssetFileRepository : Repository<AssetFile>, IAssetFileRepository
{
    public AssetFileRepository(AppDbContext context) : base(context) { }
    public async Task<IReadOnlyList<AssetFile>> GetForAssetAsync(Guid assetId, CancellationToken ct) =>
        await Set.AsNoTracking().Where(x => x.AssetId == assetId)
            .OrderByDescending(x => x.UploadedAt).ToListAsync(ct);
}

public sealed class AuditCampaignRepository : Repository<AuditCampaign>, IAuditCampaignRepository
{
    public AuditCampaignRepository(AppDbContext context) : base(context) { }
    public async Task<PagedResult<AuditCampaign>> SearchAsync(int pageNumber, int pageSize, CancellationToken ct)
    {
        var query = Set.AsNoTracking().OrderByDescending(x => x.StartedAt).ThenBy(x => x.Id);
        var total = await query.CountAsync(ct);
        var items = await query.Skip((pageNumber - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return PagedResult<AuditCampaign>.Create(items, pageNumber, pageSize, total);
    }
}

public sealed class AuditCampaignItemRepository : Repository<AuditCampaignItem>, IAuditCampaignItemRepository
{
    public AuditCampaignItemRepository(AppDbContext context) : base(context) { }
    public Task<AuditCampaignItem?> GetAsync(Guid campaignId, Guid assetId, CancellationToken ct) =>
        Set.FirstOrDefaultAsync(x => x.CampaignId == campaignId && x.AssetId == assetId, ct);

    public async Task<IReadOnlyList<AuditCampaignItem>> GetForCampaignAsync(Guid campaignId, CancellationToken ct) =>
        await Set.AsNoTracking().Where(x => x.CampaignId == campaignId).ToListAsync(ct);

    public async Task<IReadOnlyList<AuditCampaignItem>> GetDiscrepanciesAsync(Guid campaignId, CancellationToken ct) =>
        await Set.AsNoTracking().Where(x => x.CampaignId == campaignId &&
            (x.Status == AuditItemStatus.Missing || x.Status == AuditItemStatus.Damaged)).ToListAsync(ct);
}

public sealed class NotificationRepository : Repository<Notification>, INotificationRepository
{
    public NotificationRepository(AppDbContext context) : base(context) { }

    public async Task<IReadOnlyList<Notification>> GetForUserAsync(Guid? userId, int take, CancellationToken ct) =>
        await Set.AsNoTracking()
            .Where(x => x.UserId == null || x.UserId == userId)
            .OrderByDescending(x => x.CreatedAt).Take(take).ToListAsync(ct);

    public async Task<PagedResult<Notification>> SearchAsync(
        Guid? userId, int pageNumber, int pageSize, CancellationToken ct = default)
    {
        var query = Set.AsNoTracking()
            .Where(x => x.UserId == null || x.UserId == userId)
            .OrderByDescending(x => x.CreatedAt).ThenBy(x => x.Id);
        var total = await query.CountAsync(ct);
        var items = await query.Skip((pageNumber - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return PagedResult<Notification>.Create(items, pageNumber, pageSize, total);
    }

    public Task<int> CountUnreadAsync(Guid? userId, CancellationToken ct) =>
        Set.CountAsync(x => !x.IsRead && (x.UserId == null || x.UserId == userId), ct);

    public async Task<bool> TryMarkReadAsync(Guid id, Guid? userId, CancellationToken ct)
    {
        var affected = await Set.Where(x => x.Id == id && (x.UserId == null || x.UserId == userId) && !x.IsRead)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.IsRead, true), ct);
        return affected == 1;
    }

    public Task<int> MarkAllReadAsync(Guid? userId, CancellationToken ct) =>
        Set.Where(x => (x.UserId == null || x.UserId == userId) && !x.IsRead)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.IsRead, true), ct);
}

public sealed class AssetRequestRepository : Repository<AssetRequest>, IAssetRequestRepository
{
    public AssetRequestRepository(AppDbContext context) : base(context) { }
    public async Task<IReadOnlyList<AssetRequest>> GetAllForUserAsync(
        Guid? requestedByUserId = null, CancellationToken ct = default) =>
        await Set.AsNoTracking()
            .Where(x => !requestedByUserId.HasValue || x.RequestedByUserId == requestedByUserId.Value)
            .OrderByDescending(x => x.Id).ToListAsync(ct);

    public async Task<PagedResult<AssetRequest>> SearchAsync(
        AssetRequestStatus? status, int pageNumber, int pageSize,
        Guid? requestedByUserId = null, CancellationToken ct = default)
    {
        // Client-generated GUIDs are stable enough for a secondary list.
        var ordered = Set.AsNoTracking()
            .Where(x => (status == null || x.Status == status) &&
                        (!requestedByUserId.HasValue || x.RequestedByUserId == requestedByUserId.Value))
            .OrderByDescending(x => x.Id);
        var total = await ordered.CountAsync(ct);
        var items = await ordered.Skip((pageNumber - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return PagedResult<AssetRequest>.Create(items, pageNumber, pageSize, total);
    }
}

public sealed class MaintenanceScheduleRepository : Repository<MaintenanceSchedule>, IMaintenanceScheduleRepository
{
    public MaintenanceScheduleRepository(AppDbContext context) : base(context) { }
    public async Task<IReadOnlyList<MaintenanceSchedule>> GetDueAsync(DateTime asOf, CancellationToken ct) =>
        await Set.AsNoTracking().Where(x => x.IsActive && x.NextDueDate <= asOf).ToListAsync(ct);
}

public sealed class ApiKeyRepository : Repository<ApiKey>, IApiKeyRepository
{
    public ApiKeyRepository(AppDbContext context) : base(context) { }
    /// <summary>Auth lookup runs before the caller has a tenant claim.</summary>
    public Task<ApiKey?> GetByHashAsync(string hash, CancellationToken ct) =>
        Set.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.KeyHash == hash, ct);
}

public sealed class WebhookRepository : Repository<Webhook>, IWebhookRepository
{
    public WebhookRepository(AppDbContext context) : base(context) { }
    public async Task<IReadOnlyList<Webhook>> GetActiveForEventAsync(string eventType, CancellationToken ct) =>
        await Set.AsNoTracking().Where(x => x.IsActive &&
            x.EventsCsv.ToLower().Contains(eventType.ToLower())).ToListAsync(ct);
}

public sealed class WebhookDeliveryRepository : Repository<WebhookDelivery>, IWebhookDeliveryRepository
{
    public WebhookDeliveryRepository(AppDbContext context) : base(context) { }
    public async Task<PagedResult<WebhookDelivery>> SearchAsync(Guid webhookId, int pageNumber, int pageSize, CancellationToken ct)
    {
        var query = Set.AsNoTracking().Where(x => x.WebhookId == webhookId)
            .OrderByDescending(x => x.AttemptedAt).ThenBy(x => x.Id);
        var total = await query.CountAsync(ct);
        var items = await query.Skip((pageNumber - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return PagedResult<WebhookDelivery>.Create(items, pageNumber, pageSize, total);
    }
}

public sealed class SavedViewRepository : Repository<SavedView>, ISavedViewRepository
{
    public SavedViewRepository(AppDbContext context) : base(context) { }
    public async Task<IReadOnlyList<SavedView>> GetForUserAsync(Guid userId, CancellationToken ct) =>
        await Set.AsNoTracking().Where(x => x.UserId == userId || x.IsShared).ToListAsync(ct);
}

public sealed class OutboxRepository : Repository<OutboxMessage>, IOutboxRepository
{
    public OutboxRepository(AppDbContext context) : base(context) { }
    public async Task<IReadOnlyList<OutboxMessage>> GetPendingAsync(int take, CancellationToken ct) =>
        await Set.AsNoTracking().Where(x => x.ProcessedAt == null && x.Attempts < 5)
            .OrderBy(x => x.OccurredAt).Take(take).ToListAsync(ct);
}

public sealed class ScheduledReportRepository : Repository<ScheduledReport>, IScheduledReportRepository
{
    public ScheduledReportRepository(AppDbContext context) : base(context) { }

    public async Task<IReadOnlyList<ScheduledReport>> GetDueAsync(DateTime asOf, CancellationToken ct) =>
        await Set.AsNoTracking()
            .Where(x => x.IsActive && x.NextRunAt <= asOf)
            .OrderBy(x => x.NextRunAt).ThenBy(x => x.Id)
            .ToListAsync(ct);
}

public sealed class AssetExpansionRepository : Repository<Asset>, IAssetExpansionRepository
{
    public AssetExpansionRepository(AppDbContext context) : base(context) { }

    public async Task<PagedResult<Asset>> AdvancedSearchAsync(
        string? search, AssetCategory? category, AssetStatus? status,
        Guid? locationId, Guid? departmentId, Guid? vendorId,
        decimal? minCost, decimal? maxCost,
        int pageNumber, int pageSize, string? sortBy, bool descending, CancellationToken ct)
    {
        var query = Set.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.ToLower();
            query = query.Where(a => a.Name.ToLower().Contains(term) ||
                                     a.AssetTag.ToLower().Contains(term) ||
                                     (a.SerialNumber != null && a.SerialNumber.ToLower().Contains(term)));
        }
        if (category.HasValue) query = query.Where(a => a.Category == category.Value);
        if (status.HasValue) query = query.Where(a => a.Status == status.Value);
        if (locationId.HasValue) query = query.Where(a => a.LocationId == locationId.Value);
        if (departmentId.HasValue) query = query.Where(a => a.DepartmentId == departmentId.Value);
        if (vendorId.HasValue) query = query.Where(a => a.VendorId == vendorId.Value);
        if (minCost.HasValue) query = query.Where(a => a.PurchaseCost >= minCost.Value);
        if (maxCost.HasValue) query = query.Where(a => a.PurchaseCost <= maxCost.Value);

        query = sortBy?.ToLowerInvariant() switch
        {
            "name" => descending ? query.OrderByDescending(a => a.Name) : query.OrderBy(a => a.Name),
            "tag" => descending ? query.OrderByDescending(a => a.AssetTag) : query.OrderBy(a => a.AssetTag),
            "purchase" => descending ? query.OrderByDescending(a => a.PurchaseDate) : query.OrderBy(a => a.PurchaseDate),
            "cost" => descending ? query.OrderByDescending(a => a.PurchaseCost) : query.OrderBy(a => a.PurchaseCost),
            _ => descending ? query.OrderByDescending(a => a.CreatedAt).ThenBy(a => a.Id) : query.OrderBy(a => a.CreatedAt).ThenBy(a => a.Id)
        };

        var total = await query.CountAsync(ct);
        var items = await query.Skip((pageNumber - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return PagedResult<Asset>.Create(items, pageNumber, pageSize, total);
    }

    public async Task<IReadOnlyList<Asset>> GetAllForExportAsync(CancellationToken ct) =>
        await Set.AsNoTracking().OrderBy(a => a.AssetTag).ToListAsync(ct);

    public async Task<IReadOnlyList<Asset>> GetExpiringWarrantiesAsync(DateTime from, DateTime to, CancellationToken ct) =>
        await Set.AsNoTracking().Where(a => a.WarrantyExpiryDate >= from && a.WarrantyExpiryDate <= to)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<Assignment>> GetDueAssignmentsAsync(DateTime asOf, CancellationToken ct) =>
        await Context.Assignments.AsNoTracking()
            .Where(a => a.ReturnedDate == null && a.DueDate != null && a.DueDate <= asOf).ToListAsync(ct);

    public async Task<IReadOnlyList<MaintenanceLog>> GetDueMaintenanceAsync(DateTime asOf, CancellationToken ct) =>
        await Context.MaintenanceLogs.AsNoTracking()
            .Where(m => m.Status != MaintenanceStatus.Resolved && m.DueDate != null && m.DueDate <= asOf)
            .ToListAsync(ct);
}

public sealed class EscalationPolicyRepository : Repository<EscalationPolicy>, IEscalationPolicyRepository
{
    public EscalationPolicyRepository(AppDbContext context) : base(context) { }

    public async Task<IReadOnlyList<EscalationPolicy>> GetActiveAsync(CancellationToken ct) =>
        await Set.AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.Name).ToListAsync(ct);
}

public sealed class DelegationRepository : Repository<Delegation>, IDelegationRepository
{
    public DelegationRepository(AppDbContext context) : base(context) { }

    public async Task<Delegation?> GetActiveForUserAsync(
        Guid fromUserId, DateTime asOf, CancellationToken ct) =>
        await Set.AsNoTracking()
            .Where(x => x.IsActive && x.FromUserId == fromUserId &&
                        x.StartsAt <= asOf && x.EndsAt >= asOf)
            .OrderByDescending(x => x.StartsAt)
            .FirstOrDefaultAsync(ct);
}

public sealed class EscalationRecordRepository : Repository<EscalationRecord>, IEscalationRecordRepository
{
    public EscalationRecordRepository(AppDbContext context) : base(context) { }

    public Task<bool> ExistsAsync(string entityType, Guid entityId, string level, CancellationToken ct) =>
        Set.AnyAsync(x => x.EntityType == entityType && x.EntityId == entityId && x.Level == level, ct);
}

public sealed class HrisSyncRunRepository : Repository<HrisSyncRun>, IHrisSyncRunRepository
{
    public HrisSyncRunRepository(AppDbContext context) : base(context) { }
}

public sealed class WarrantyClaimRepository : Repository<WarrantyClaim>, IWarrantyClaimRepository
{
    public WarrantyClaimRepository(AppDbContext context) : base(context) { }

    public async Task<IReadOnlyList<WarrantyClaim>> GetForAssetAsync(Guid assetId, CancellationToken ct) =>
        await Set.AsNoTracking().Where(x => x.AssetId == assetId)
            .OrderByDescending(x => x.ClaimDate).ThenBy(x => x.Id).ToListAsync(ct);

    public Task<bool> ClaimNumberExistsAsync(string claimNumber, Guid? exceptId, CancellationToken ct) =>
        Set.AnyAsync(x => x.ClaimNumber.ToLower() == claimNumber.ToLower() && x.Id != exceptId, ct);
}

public sealed class RepairRecordRepository : Repository<RepairRecord>, IRepairRecordRepository
{
    public RepairRecordRepository(AppDbContext context) : base(context) { }

    public async Task<IReadOnlyList<RepairRecord>> GetForAssetAsync(Guid assetId, CancellationToken ct) =>
        await Set.AsNoTracking().Where(x => x.AssetId == assetId)
            .OrderByDescending(x => x.SentDate).ThenBy(x => x.Id).ToListAsync(ct);
}

public sealed class KioskTransactionRepository : Repository<KioskTransaction>, IKioskTransactionRepository
{
    public KioskTransactionRepository(AppDbContext context) : base(context) { }

    public async Task<IReadOnlyList<KioskTransaction>> GetWithDetailsAsync(CancellationToken ct) =>
        await Set.AsNoTracking()
            .OrderByDescending(x => x.CheckedOutAt).ThenBy(x => x.Id)
            .ToListAsync(ct);

    public Task<KioskTransaction?> GetWithDetailsByIdAsync(Guid id, CancellationToken ct) =>
        Set.FirstOrDefaultAsync(x => x.Id == id, ct);
}

public sealed class DuplicateAssetRepository : IDuplicateAssetRepository
{
    private readonly AppDbContext _context;

    public DuplicateAssetRepository(AppDbContext context) => _context = context;

    public async Task<IReadOnlyList<DuplicateGroupDto>> GetDuplicatesAsync(CancellationToken ct)
    {
        // The tenant/deleted filters on Assets apply here, so one tenant can
        // never see another tenant's tags or serial numbers.
        var assets = await _context.Assets.AsNoTracking()
            .Select(x => new { x.Id, x.AssetTag, x.SerialNumber })
            .ToListAsync(ct);

        var groups = new List<DuplicateGroupDto>();
        groups.AddRange(BuildGroups("AssetTag",
            assets.Select(x => ((Guid Id, string? Value))(x.Id, x.AssetTag))));
        groups.AddRange(BuildGroups("SerialNumber", assets.Select(x => (x.Id, Value: x.SerialNumber))));
        return groups.OrderBy(x => x.Key).ThenBy(x => x.Value, StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static IEnumerable<DuplicateGroupDto> BuildGroups(
        string key, IEnumerable<(Guid Id, string? Value)> values)
    {
        return values
            .Where(x => !string.IsNullOrWhiteSpace(x.Value))
            .GroupBy(x => x.Value!.Trim(), StringComparer.OrdinalIgnoreCase)
            .Where(group => group.Count() > 1)
            .Select(group => new DuplicateGroupDto(
                key,
                group.Key,
                group.Count(),
                group.Select(x => x.Id).OrderBy(id => id).ToList()));
    }
}

public sealed class RetentionPolicyRepository : Repository<RetentionPolicy>, IRetentionPolicyRepository
{
    public RetentionPolicyRepository(AppDbContext context) : base(context) { }

    public Task<RetentionPolicy?> GetByEntityTypeAsync(string entityType, CancellationToken ct) =>
        Set.FirstOrDefaultAsync(x => x.EntityType.ToLower() == entityType.ToLower(), ct);
}

public sealed class TenantPlanRepository : Repository<TenantPlan>, ITenantPlanRepository
{
    public TenantPlanRepository(AppDbContext context) : base(context) { }

    public Task<TenantPlan?> GetCurrentAsync(CancellationToken ct) =>
        Set.AsNoTracking().FirstOrDefaultAsync(ct);
}

public sealed class TenantBrandingRepository : Repository<TenantBranding>, ITenantBrandingRepository
{
    public TenantBrandingRepository(AppDbContext context) : base(context) { }

    public Task<TenantBranding?> GetCurrentAsync(CancellationToken ct) =>
        Set.AsNoTracking().FirstOrDefaultAsync(ct);
}

public sealed class PrivacyDataRepository : IPrivacyDataRepository
{
    private readonly AppDbContext _context;

    public PrivacyDataRepository(AppDbContext context) => _context = context;

    public async Task<IReadOnlyList<Assignment>> GetAssignmentsForUserAsync(Guid userId, CancellationToken ct) =>
        await _context.Assignments.AsNoTracking()
            .Include(x => x.Asset)
            .Where(x => x.AssignedToUserId == userId)
            .OrderByDescending(x => x.AssignedDate).ThenBy(x => x.Id)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<AssetRequest>> GetRequestsForUserAsync(Guid userId, CancellationToken ct) =>
        await _context.AssetRequests.AsNoTracking()
            .Where(x => x.RequestedByUserId == userId)
            .OrderByDescending(x => x.Id).ToListAsync(ct);

    public async Task<IReadOnlyList<AuditEntry>> GetAuditEntriesForUserAsync(Guid userId, CancellationToken ct) =>
        await _context.AuditEntries.AsNoTracking()
            .Where(x => x.ActorUserId == userId)
            .OrderByDescending(x => x.OccurredAt).ThenBy(x => x.Id)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<AssetFile>> GetFilesForUserAsync(Guid userId, CancellationToken ct) =>
        await _context.AssetFiles.AsNoTracking()
            .Where(x => x.UploadedByUserId == userId)
            .OrderByDescending(x => x.UploadedAt).ThenBy(x => x.Id)
            .ToListAsync(ct);
}
