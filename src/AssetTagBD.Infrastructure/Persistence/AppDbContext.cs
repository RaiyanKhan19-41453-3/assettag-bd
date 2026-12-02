using System.Security.Cryptography;
using System.Text;
using AssetTagBD.Application.Common.Interfaces;
using AssetTagBD.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace AssetTagBD.Infrastructure.Persistence;

/// <summary>
/// The single EF Core context for AssetTag BD. Every tenant-owned entity has a
/// global query filter, so a user can never read another organisation's data —
/// even if a developer forgets to add a Where clause in a handler.
/// </summary>
public sealed class AppDbContext : DbContext, IUnitOfWork
{
    private readonly Guid? _currentTenantId;

    // Used by `dotnet ef` at design time. No tenant is available then.
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    // Used by dependency injection at runtime.
    public AppDbContext(DbContextOptions<AppDbContext> options, ICurrentUserService currentUser)
        : base(options)
    {
        _currentTenantId = currentUser.TenantId;
    }

    public DbSet<Tenant> Tenants => Set<Tenant>();

    public DbSet<User> Users => Set<User>();

    public DbSet<Asset> Assets => Set<Asset>();

    public DbSet<Assignment> Assignments => Set<Assignment>();

    public DbSet<MaintenanceLog> MaintenanceLogs => Set<MaintenanceLog>();

    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    public DbSet<PasswordResetToken> PasswordResetTokens => Set<PasswordResetToken>();

    public DbSet<AuditEntry> AuditEntries => Set<AuditEntry>();

    public DbSet<Location> Locations => Set<Location>();

    public DbSet<Department> Departments => Set<Department>();

    public DbSet<Vendor> Vendors => Set<Vendor>();

    public DbSet<CustomFieldDefinition> CustomFieldDefinitions => Set<CustomFieldDefinition>();

    public DbSet<AssetCustomFieldValue> AssetCustomFieldValues => Set<AssetCustomFieldValue>();

    public DbSet<AssetFile> AssetFiles => Set<AssetFile>();

    public DbSet<AuditCampaign> AuditCampaigns => Set<AuditCampaign>();

    public DbSet<AuditCampaignItem> AuditCampaignItems => Set<AuditCampaignItem>();

    public DbSet<Notification> Notifications => Set<Notification>();

    public DbSet<AssetRequest> AssetRequests => Set<AssetRequest>();

    public DbSet<MaintenanceSchedule> MaintenanceSchedules => Set<MaintenanceSchedule>();

    public DbSet<ApiKey> ApiKeys => Set<ApiKey>();

    public DbSet<Webhook> Webhooks => Set<Webhook>();

    public DbSet<WebhookDelivery> WebhookDeliveries => Set<WebhookDelivery>();

    public DbSet<SavedView> SavedViews => Set<SavedView>();

    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    public DbSet<RateLimitCounter> RateLimitCounters => Set<RateLimitCounter>();

    public DbSet<ScheduledReport> ScheduledReports => Set<ScheduledReport>();

    public DbSet<EscalationPolicy> EscalationPolicies => Set<EscalationPolicy>();
    public DbSet<Delegation> Delegations => Set<Delegation>();
    public DbSet<EscalationRecord> EscalationRecords => Set<EscalationRecord>();
    public DbSet<HrisSyncRun> HrisSyncRuns => Set<HrisSyncRun>();
    public DbSet<WarrantyClaim> WarrantyClaims => Set<WarrantyClaim>();
    public DbSet<RepairRecord> RepairRecords => Set<RepairRecord>();

    public DbSet<KioskTransaction> KioskTransactions => Set<KioskTransaction>();
    public DbSet<RetentionPolicy> RetentionPolicies => Set<RetentionPolicy>();
    public DbSet<TenantPlan> TenantPlans => Set<TenantPlan>();
    public DbSet<TenantBranding> TenantBrandings => Set<TenantBranding>();

    /// <summary>
    /// Write-side tenant guard. A handler that forgets to set TenantId gets the
    /// current tenant stamped in; a handler that tries to write another tenant's
    /// row fails loudly instead of producing invisible data. Auth/seed paths are
    /// deliberately excluded because they create identities before a tenant claim exists.
    /// </summary>
    private static readonly HashSet<string> AuthBypassTables = new(StringComparer.Ordinal)
    {
        nameof(Tenant), nameof(User), nameof(RefreshToken), nameof(PasswordResetToken)
    };

    private void ApplyTenantRules()
    {
        foreach (var entry in ChangeTracker.Entries())
        {
            if (entry.State is not (EntityState.Added or EntityState.Modified or EntityState.Deleted)) continue;
            var entityType = entry.Entity.GetType().Name;
            if (AuthBypassTables.Contains(entityType)) continue;

            if (entry.Metadata.FindProperty("TenantId") is null) continue;
            var property = entry.Property("TenantId");

            if (entry.State == EntityState.Modified &&
                entry.Metadata.FindProperty("UpdatedAt") is not null)
            {
                entry.Property("UpdatedAt").CurrentValue = DateTime.UtcNow;
            }

            // AuditEntry is append-only and may be written by anonymous/auth flows.
            // When a tenant context exists, enforce strict tenant matching; without
            // one, allow only explicit, non-cross-tenant writes.
            if (entityType == nameof(AuditEntry))
            {
                var value = (Guid)property.CurrentValue!;
                if (_currentTenantId.HasValue)
                {
                    if (value == Guid.Empty)
                    {
                        property.CurrentValue = _currentTenantId.Value;
                    }
                    else if (value != _currentTenantId.Value)
                    {
                        throw new InvalidOperationException("Cross-tenant write attempted on AuditEntry.");
                    }
                }
                else if (entry.State != EntityState.Added)
                {
                    throw new InvalidOperationException("Audit entries are append-only.");
                }

                if (entry.State == EntityState.Deleted)
                {
                    throw new InvalidOperationException("Audit entries cannot be deleted.");
                }
                continue;
            }

            if (entry.State == EntityState.Added)
            {
                var value = (Guid)property.CurrentValue!;
                if (value == Guid.Empty)
                {
                    if (_currentTenantId is null)
                    {
                        throw new InvalidOperationException(
                            $"Cannot add {entityType} without a tenant context.");
                    }
                    property.CurrentValue = _currentTenantId.Value;
                }
                else if (_currentTenantId.HasValue && value != _currentTenantId.Value)
                {
                    throw new InvalidOperationException(
                        $"Cross-tenant write attempted on {entityType}.");
                }
            }
            else if (_currentTenantId.HasValue &&
                     property.IsModified &&
                     (Guid)property.CurrentValue! != (Guid)property.OriginalValue!)
            {
                throw new InvalidOperationException("TenantId cannot be changed.");
            }
            else if (entry.State == EntityState.Modified && _currentTenantId.HasValue &&
                     (Guid)property.CurrentValue! != _currentTenantId.Value)
            {
                throw new InvalidOperationException("Cross-tenant write attempted.");
            }
            else if (entry.State == EntityState.Deleted && _currentTenantId.HasValue &&
                     (Guid)property.CurrentValue! != _currentTenantId.Value)
            {
                throw new InvalidOperationException("Cross-tenant delete attempted.");
            }
        }
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        ApplyTenantRules();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override async Task<int> SaveChangesAsync(
        bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        ApplyTenantRules();
        return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private WorkTransaction? _currentTransaction;

    public IWorkTransaction? CurrentTransaction => _currentTransaction;

    public async Task<IWorkTransaction> BeginTransactionAsync(CancellationToken cancellationToken = default)
    {
        if (_currentTransaction is not null)
        {
            return new WorkTransaction(_currentTransaction.Transaction, isOwner: false);
        }

        var transaction = await Database.BeginTransactionAsync(cancellationToken);
        _currentTransaction = new WorkTransaction(transaction, isOwner: true,
            onDispose: () => _currentTransaction = null);
        return _currentTransaction;
    }

    public async Task AcquireAdvisoryLockAsync(string key, CancellationToken cancellationToken = default)
    {
        if (_currentTransaction is null)
            throw new InvalidOperationException("AcquireAdvisoryLockAsync requires an active transaction.");

        // Stable 32+32-bit key from SHA-256; PostgreSQL pg_advisory_xact_lock(int, int).
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(key));
        var k1 = BitConverter.ToInt32(hash, 0);
        var k2 = BitConverter.ToInt32(hash, 4);
        await Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock({k1}, {k2})", cancellationToken);
    }

    public bool IsSerializationFailure(Exception exception)
    {
        // Avoid leaking Npgsql types to Application. PostgreSQL serialization/deadlock
        // SQLSTATEs are exposed via exception.ToString()/InnerException.ToString().
        var text = exception + " " + exception.InnerException;
        return exception is DbUpdateConcurrencyException ||
               text.Contains("40001", StringComparison.Ordinal) || // serialization_failure
               text.Contains("40P01", StringComparison.Ordinal) || // deadlock_detected
               text.Contains("23505", StringComparison.Ordinal);   // unique_violation
    }

    public void ClearTrackedChanges() => ChangeTracker.Clear();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

        // The filter captures this context instance, so EF evaluates _currentTenantId
        // per request rather than baking the first request's tenant into the model.
        modelBuilder.Entity<User>().HasQueryFilter(e => e.TenantId == _currentTenantId);
        modelBuilder.Entity<Asset>().HasQueryFilter(e =>
            e.TenantId == _currentTenantId && e.DeletedAt == null);
        modelBuilder.Entity<Assignment>().HasQueryFilter(e => e.TenantId == _currentTenantId);
        modelBuilder.Entity<MaintenanceLog>().HasQueryFilter(e => e.TenantId == _currentTenantId);
        modelBuilder.Entity<RefreshToken>().HasQueryFilter(e => e.TenantId == _currentTenantId);
        modelBuilder.Entity<PasswordResetToken>().HasQueryFilter(e => e.TenantId == _currentTenantId);
        modelBuilder.Entity<AuditEntry>().HasQueryFilter(e => e.TenantId == _currentTenantId);
        modelBuilder.Entity<Location>().HasQueryFilter(e => e.TenantId == _currentTenantId);
        modelBuilder.Entity<Department>().HasQueryFilter(e => e.TenantId == _currentTenantId);
        modelBuilder.Entity<Vendor>().HasQueryFilter(e => e.TenantId == _currentTenantId);
        modelBuilder.Entity<CustomFieldDefinition>().HasQueryFilter(e => e.TenantId == _currentTenantId);
        modelBuilder.Entity<AssetCustomFieldValue>().HasQueryFilter(e => e.TenantId == _currentTenantId);
        modelBuilder.Entity<AssetFile>().HasQueryFilter(e => e.TenantId == _currentTenantId);
        modelBuilder.Entity<AuditCampaign>().HasQueryFilter(e => e.TenantId == _currentTenantId);
        modelBuilder.Entity<AuditCampaignItem>().HasQueryFilter(e => e.TenantId == _currentTenantId);
        modelBuilder.Entity<Notification>().HasQueryFilter(e => e.TenantId == _currentTenantId);
        modelBuilder.Entity<AssetRequest>().HasQueryFilter(e => e.TenantId == _currentTenantId);
        modelBuilder.Entity<MaintenanceSchedule>().HasQueryFilter(e => e.TenantId == _currentTenantId);
        modelBuilder.Entity<ApiKey>().HasQueryFilter(e => e.TenantId == _currentTenantId);
        modelBuilder.Entity<Webhook>().HasQueryFilter(e => e.TenantId == _currentTenantId);
        modelBuilder.Entity<WebhookDelivery>().HasQueryFilter(e => e.TenantId == _currentTenantId);
        modelBuilder.Entity<SavedView>().HasQueryFilter(e => e.TenantId == _currentTenantId);
        modelBuilder.Entity<OutboxMessage>().HasQueryFilter(e => e.TenantId == _currentTenantId);
        modelBuilder.Entity<ScheduledReport>().HasQueryFilter(e => e.TenantId == _currentTenantId);
        modelBuilder.Entity<EscalationPolicy>().HasQueryFilter(e => e.TenantId == _currentTenantId);
        modelBuilder.Entity<Delegation>().HasQueryFilter(e => e.TenantId == _currentTenantId);
        modelBuilder.Entity<EscalationRecord>().HasQueryFilter(e => e.TenantId == _currentTenantId);
        modelBuilder.Entity<HrisSyncRun>().HasQueryFilter(e => e.TenantId == _currentTenantId);
        modelBuilder.Entity<WarrantyClaim>().HasQueryFilter(e => e.TenantId == _currentTenantId);
        modelBuilder.Entity<RepairRecord>().HasQueryFilter(e => e.TenantId == _currentTenantId);
        modelBuilder.Entity<KioskTransaction>().HasQueryFilter(e => e.TenantId == _currentTenantId);
        modelBuilder.Entity<RetentionPolicy>().HasQueryFilter(e => e.TenantId == _currentTenantId);
        modelBuilder.Entity<TenantPlan>().HasQueryFilter(e => e.TenantId == _currentTenantId);
        modelBuilder.Entity<TenantBranding>().HasQueryFilter(e => e.TenantId == _currentTenantId);
    }
}
