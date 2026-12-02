using System.Net;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using AssetTagBD.Application.Common.Interfaces;
using AssetTagBD.Application.Common.Models;
using AssetTagBD.Application.Features.AuditCampaigns;
using AssetTagBD.Application.Features.Escalations;
using AssetTagBD.Application.Features.Integrations;
using AssetTagBD.Application.Features.Reports;
using AssetTagBD.Domain.Entities;
using AssetTagBD.Domain.Enums;
using AssetTagBD.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace AssetTagBD.Infrastructure.Services;

/// <summary>
/// Tenant-aware idempotent worker: reminders, recurring maintenance tickets and
/// webhook/outbox delivery. It uses an explicit tenant override because there is
/// no HTTP claim in a background thread.
/// </summary>
public sealed class ExpansionWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ITenantOverride _tenantOverride;
    private readonly IWebhookSigner _signer;
    private readonly ILogger<ExpansionWorker> _logger;

    public ExpansionWorker(
        IServiceScopeFactory scopeFactory,
        ITenantOverride tenantOverride,
        IWebhookSigner signer,
        ILogger<ExpansionWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _tenantOverride = tenantOverride;
        _signer = signer;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Let startup migrations and seeding finish before the first sweep.
        await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken);
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await SweepAsync(stoppingToken);
            }
            catch (Exception exception)
            {
                _logger.LogError(exception, "Background sweep failed.");
            }
            await Task.Delay(TimeSpan.FromMinutes(5), stoppingToken);
        }
    }

    private async Task SweepAsync(CancellationToken cancellationToken)
    {
        using var rootScope = _scopeFactory.CreateScope();
        var rootDb = rootScope.ServiceProvider.GetRequiredService<AppDbContext>();
        var tenants = await rootDb.Tenants.IgnoreQueryFilters()
            .Where(x => x.IsActive).Select(x => x.Id).ToListAsync(cancellationToken);

        foreach (var tenantId in tenants)
        {
            _tenantOverride.Set(tenantId);
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                // Each sweep is isolated: one failing query must not suppress the others.
                foreach (var sweep in new Func<Task>[]
                {
                    () => PurgeExpiredDataAsync(db, tenantId, cancellationToken),
                    () => GenerateRemindersAsync(db, tenantId, cancellationToken),
                    () => GenerateRecurringTicketsAsync(db, cancellationToken),
                    () => EvaluateEscalationsAsync(db, tenantId, cancellationToken)
                })
                {
                    try
                    {
                        await sweep();
                    }
                    catch (Exception exception)
                    {
                        _logger.LogError(exception, "Tenant sweep failed for {TenantId}.", tenantId);
                    }
                }
                {
                    // A failed reminder/ticket sweep must never suppress scheduled
                    // reports or webhook delivery.
                    try
                    {
                        await DeliverScheduledReportsAsync(scope.ServiceProvider, tenantId, cancellationToken);
                    }
                    catch (Exception exception)
                    {
                        _logger.LogError(exception,
                            "Scheduled report sweep failed for tenant {TenantId}.", tenantId);
                    }

                    try
                    {
                        await DeliverOutboxAsync(scope.ServiceProvider, db, cancellationToken);
                    }
                    catch (Exception exception)
                    {
                        _logger.LogError(exception,
                            "Outbox delivery failed for tenant {TenantId}.", tenantId);
                    }
                }
            }
            catch (Exception exception)
            {
                _logger.LogError(exception, "Sweep failed for tenant {TenantId}.", tenantId);
            }
            finally
            {
                _tenantOverride.Set(null);
            }
        }
    }

    /// <summary>
    /// Retention sweep. Only disposable rows are removed. AuditEntries are
    /// deliberately NEVER purged: they are append-only and a database trigger
    /// denies UPDATE/DELETE on that table, so an "Audit" policy is configuration
    /// only. When a tenant has no policies the safe default is 365 days.
    /// </summary>
    private async Task PurgeExpiredDataAsync(
        AppDbContext db, Guid tenantId, CancellationToken cancellationToken)
    {
        var policies = await db.RetentionPolicies.AsNoTracking()
            .Where(policy => policy.IsActive)
            .ToListAsync(cancellationToken);

        // Defaults apply per type even when an unrelated (e.g. Audit) policy exists.
        var rules = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            ["notification"] = 365,
            ["outbox"] = 365,
            ["webhookdelivery"] = 365
        };
        foreach (var policy in policies)
        {
            var key = policy.EntityType.Trim();
            if (rules.ContainsKey(key))
            {
                rules[key] = Math.Max(1, policy.RetentionDays);
            }
        }

        var now = DateTime.UtcNow;
        foreach (var (entityType, retentionDays) in rules)
        {
            var cutoff = now.AddDays(-Math.Max(1, retentionDays));
            try
            {
                var deleted = entityType switch
                {
                    "notification" => await db.Notifications
                        .Where(row => row.TenantId == tenantId && row.CreatedAt < cutoff)
                        .ExecuteDeleteAsync(cancellationToken),
                    "outbox" => await db.OutboxMessages
                        .Where(row => row.TenantId == tenantId && row.OccurredAt < cutoff &&
                                      (row.ProcessedAt != null || row.Attempts >= 5))
                        .ExecuteDeleteAsync(cancellationToken),
                    "webhookdelivery" => await db.WebhookDeliveries
                        .Where(row => row.TenantId == tenantId && row.AttemptedAt < cutoff)
                        .ExecuteDeleteAsync(cancellationToken),
                    // Audit is accepted by the API but intentionally has no purge.
                    _ => 0
                };
                if (deleted > 0)
                {
                    _logger.LogInformation(
                        "Purged {Count} expired {EntityType} rows for tenant {TenantId}.",
                        deleted, entityType, tenantId);
                }
            }
            catch (Exception exception)
            {
                _logger.LogWarning(exception,
                    "Retention purge for {EntityType} failed for tenant {TenantId}.",
                    entityType, tenantId);
            }
        }
    }

    private async Task GenerateRemindersAsync(AppDbContext db, Guid tenantId, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var due = await db.Assignments.AsNoTracking()
            .Where(x => x.ReturnedDate == null && x.DueDate != null && x.DueDate <= now)
            .Select(x => new { x.Id, x.AssignedToUserId }).ToListAsync(cancellationToken);
        var warranties = await db.Assets.AsNoTracking()
            .Where(x => x.WarrantyExpiryDate != null &&
                        x.WarrantyExpiryDate <= now.AddDays(30) &&
                        x.WarrantyExpiryDate >= now)
            .Select(x => new { x.Id, x.AssetTag }).ToListAsync(cancellationToken);
        var maintenance = await db.MaintenanceLogs.AsNoTracking()
            .Where(x => x.Status != MaintenanceStatus.Resolved && x.DueDate != null && x.DueDate <= now)
            .Select(x => new { x.Id, x.IssueDescription }).ToListAsync(cancellationToken);

        foreach (var item in due)
        {
            await AddOnceAsync(db, tenantId, NotificationType.AssignmentDue, "Assignment", item.Id,
                item.AssignedToUserId, "Assignment due", "An assigned asset is due for return.", cancellationToken);
        }
        foreach (var item in warranties)
        {
            await AddOnceAsync(db, tenantId, NotificationType.WarrantyExpiry, "Asset", item.Id, null,
                "Warranty expiring", $"Warranty for {item.AssetTag} expires within 30 days.", cancellationToken);
        }
        foreach (var item in maintenance)
        {
            await AddOnceAsync(db, tenantId, NotificationType.MaintenanceDue, "MaintenanceLog", item.Id, null,
                "Maintenance overdue", item.IssueDescription, cancellationToken);
        }
    }

    private static async Task AddOnceAsync(
        AppDbContext db, Guid tenantId, NotificationType type, string entityType, Guid entityId,
        Guid? userId, string title, string body, CancellationToken cancellationToken)
    {
        var exists = await db.Notifications.AnyAsync(x => x.Type == type &&
            x.EntityType == entityType && x.EntityId == entityId, cancellationToken);
        if (exists) return;
        var notification = new Notification
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            UserId = userId,
            Type = type,
            EntityType = entityType,
            EntityId = entityId,
            Title = title,
            Body = body.Length <= 2000 ? body : body[..2000],
            CreatedAt = DateTime.UtcNow
        };
        await db.Notifications.AddAsync(notification, cancellationToken);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // Another worker won the unique-index race; keep this sweep's other notifications.
            db.Entry(notification).State = Microsoft.EntityFrameworkCore.EntityState.Detached;
        }
    }

    private async Task GenerateRecurringTicketsAsync(AppDbContext db, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var due = await db.MaintenanceSchedules.AsNoTracking()
            .Where(x => x.IsActive && x.NextDueDate <= now).ToListAsync(cancellationToken);
        foreach (var schedule in due)
        {
            var alreadyOpen = await db.MaintenanceLogs.AnyAsync(x => x.AssetId == schedule.AssetId &&
                x.ScheduleId == schedule.Id && x.Status != MaintenanceStatus.Resolved, cancellationToken);
            if (alreadyOpen) continue;

            var asset = await db.Assets.FirstOrDefaultAsync(x => x.Id == schedule.AssetId, cancellationToken);
            if (asset is null || asset.Status is AssetStatus.Disposed or AssetStatus.Retired) continue;

            // Fetch the reporter outside the filter-free worker context.
            var reporterId = await db.Users.AsNoTracking().Select(x => x.Id).FirstOrDefaultAsync(cancellationToken);
            if (reporterId == Guid.Empty) continue;

            asset.Status = AssetStatus.UnderMaintenance;
            db.Assets.Update(asset);

            var ticket = new MaintenanceLog
            {
                Id = Guid.NewGuid(),
                TenantId = schedule.TenantId,
                AssetId = schedule.AssetId,
                ScheduleId = schedule.Id,
                ReportedByUserId = reporterId,
                IssueDescription = schedule.Title,
                Status = MaintenanceStatus.Reported,
                DueDate = schedule.NextDueDate,
                CreatedAt = now
            };
            await db.MaintenanceLogs.AddAsync(ticket, cancellationToken);

            schedule.NextDueDate = schedule.NextDueDate.AddDays(Math.Max(1, schedule.IntervalDays));
            schedule.LastGeneratedAt = now;
            db.MaintenanceSchedules.Update(schedule);

            try
            {
                await db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException)
            {
                // Another replica generated this ticket. Discard only this
                // schedule's staged changes and continue with the rest.
                db.Entry(ticket).State = Microsoft.EntityFrameworkCore.EntityState.Detached;
                db.Entry(schedule).State = Microsoft.EntityFrameworkCore.EntityState.Detached;
                if (db.Entry(asset).State != Microsoft.EntityFrameworkCore.EntityState.Detached)
                {
                    db.Entry(asset).State = Microsoft.EntityFrameworkCore.EntityState.Detached;
                }
            }
        }
    }

    /// <summary>
    /// SLA sweep. The unique index on (TenantId, EntityType, EntityId, Level)
    /// makes each level idempotent; a duplicate insert is caught per record so
    /// one racing replica can never suppress the remaining escalations.
    /// </summary>
    private async Task EvaluateEscalationsAsync(
        AppDbContext db, Guid tenantId, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var policies = await db.EscalationPolicies.AsNoTracking()
            .Where(x => x.IsActive).ToListAsync(cancellationToken);
        if (policies.Count == 0) return;

        foreach (var policy in policies)
        {
            try
            {
                var entityType = EscalationTypes.Normalize(policy.EntityType);
                List<(Guid Id, DateTime? Due)> candidates;
                if (entityType == EscalationTypes.Maintenance)
                {
                    candidates = await db.MaintenanceLogs.AsNoTracking()
                        .Where(x => x.Status != MaintenanceStatus.Resolved && x.DueDate != null)
                        .Select(x => new ValueTuple<Guid, DateTime?>(x.Id, x.DueDate))
                        .ToListAsync(cancellationToken);
                }
                else if (entityType == EscalationTypes.AssetRequest)
                {
                    candidates = await db.AssetRequests.AsNoTracking()
                        .Where(x => x.Status == AssetRequestStatus.Pending && x.NeededBy != null)
                        .Select(x => new ValueTuple<Guid, DateTime?>(x.Id, x.NeededBy))
                        .ToListAsync(cancellationToken);
                }
                else
                {
                    continue;
                }

                var notifiedUserId = await ResolveNotifiedUserAsync(
                    db, policy.EscalateToUserId, now, cancellationToken);

                foreach (var candidate in candidates)
                {
                    if (!candidate.Due.HasValue) continue;
                    var due = candidate.Due.Value;

                    if (now >= due.AddHours(-policy.WarningHours))
                    {
                        await RaiseEscalationAsync(db, tenantId, policy.Id, policy.Name, entityType, candidate.Id,
                            "Warning", notifiedUserId, now, cancellationToken);
                    }
                    if (now >= due.AddHours(policy.BreachHours))
                    {
                        await RaiseEscalationAsync(db, tenantId, policy.Id, policy.Name, entityType, candidate.Id,
                            "Breach", notifiedUserId, now, cancellationToken);
                    }
                }
            }
            catch (Exception exception)
            {
                _logger.LogWarning(exception,
                    "Escalation policy {PolicyId} failed for tenant {TenantId}.", policy.Id, tenantId);
            }
        }
    }

    private static async Task<Guid> ResolveNotifiedUserAsync(
        AppDbContext db, Guid escalateToUserId, DateTime now, CancellationToken cancellationToken) =>
        await db.Delegations.AsNoTracking()
            .Where(x => x.IsActive && x.FromUserId == escalateToUserId &&
                        x.StartsAt <= now && x.EndsAt >= now)
            .OrderByDescending(x => x.StartsAt)
            .Select(x => (Guid?)x.ToUserId)
            .FirstOrDefaultAsync(cancellationToken) ?? escalateToUserId;

    private static async Task RaiseEscalationAsync(
        AppDbContext db, Guid tenantId, Guid policyId, string policyName, string entityType, Guid entityId,
        string level, Guid? notifiedUserId, DateTime now, CancellationToken cancellationToken)
    {
        // Also honor legacy rows created before EscalationPolicyId existed; they
        // were migrated with Guid.Empty and should still suppress duplicates.
        if (await db.EscalationRecords.AnyAsync(x =>
                x.EntityType == entityType && x.EntityId == entityId && x.Level == level &&
                (x.EscalationPolicyId == policyId || x.EscalationPolicyId == Guid.Empty),
                cancellationToken))
        {
            return;
        }

        var record = new EscalationRecord
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            EntityType = entityType,
            EntityId = entityId,
            Level = level,
            EscalationPolicyId = policyId,
            NotifiedUserId = notifiedUserId,
            CreatedAt = now
        };
        var notification = new Notification
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            UserId = notifiedUserId,
            Type = NotificationType.System,
            EntityType = entityType,
            EntityId = entityId,
            Title = level == "Breach" ? "SLA breach" : "SLA warning",
            Body = Truncate($"{policyName}: {entityType} {entityId} reached the {level} SLA threshold.", 2000),
            CreatedAt = now
        };

        await db.EscalationRecords.AddAsync(record, cancellationToken);
        await db.Notifications.AddAsync(notification, cancellationToken);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // Another replica won the unique-index race. Discard only this pair.
            db.Entry(record).State = Microsoft.EntityFrameworkCore.EntityState.Detached;
            db.Entry(notification).State = Microsoft.EntityFrameworkCore.EntityState.Detached;
        }
    }

    private async Task DeliverScheduledReportsAsync(
        IServiceProvider services, Guid tenantId, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var due = await services.GetRequiredService<IScheduledReportRepository>()
            .GetDueAsync(now, cancellationToken);

        foreach (var report in due)
        {
            try
            {
                // One isolated scope per report: a failure here cannot leave a
                // broken DbContext behind for the next report or the outbox.
                using var scope = _scopeFactory.CreateScope();
                await DeliverScheduledReportAsync(
                    scope.ServiceProvider, report, now, cancellationToken);
            }
            catch (Exception exception)
            {
                _logger.LogWarning(exception,
                    "Scheduled report {Id} failed for tenant {TenantId}.", report.Id, tenantId);
                await RecordScheduledReportFailureAsync(report, now, exception, cancellationToken);
            }
        }
    }

    private async Task DeliverScheduledReportAsync(
        IServiceProvider services, ScheduledReport report, DateTime now,
        CancellationToken cancellationToken)
    {
        var db = services.GetRequiredService<AppDbContext>();
        var interval = Math.Max(1, report.IntervalDays);

        // Claim with a short lease, not the full interval: if generation or SMTP
        // fails, the report must be retried rather than skipped for days.
        var claimed = await db.ScheduledReports
            .Where(x => x.Id == report.Id && x.IsActive && x.NextRunAt <= now)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(x => x.NextRunAt, now.AddMinutes(10)),
                cancellationToken);
        if (claimed == 0) return;

        var type = report.ReportType.Trim().ToLowerInvariant();
        var format = report.Format.Trim().ToLowerInvariant() == "csv" ? "csv" : "xlsx";
        var mediator = services.GetRequiredService<IMediator>();

        Result<ReportTable> tableResult = type switch
        {
            "assets" => await mediator.Send(new GetAssetsReportQuery(), cancellationToken),
            "audit" => await mediator.Send(new GetAuditReportQuery(), cancellationToken),
            "campaign" when report.CampaignId.HasValue =>
                await mediator.Send(new GetAuditCampaignReportQuery(report.CampaignId.Value), cancellationToken),
            _ => Result.Failure<ReportTable>(
                AppErrors.BadRequest($"Unsupported report type '{report.ReportType}'."))
        };

        string? error = tableResult.IsFailure ? tableResult.Error.Message : null;

        if (tableResult.IsSuccess)
        {
            var writer = services.GetRequiredService<IReportWriter>();
            var bytes = format == "csv"
                ? writer.ToCsv(tableResult.Value!)
                : writer.ToXlsx(tableResult.Value!);
            var sender = services.GetRequiredService<IEmailSender>();
            var subject = $"Scheduled report: {report.Name}";
            var body = $"<p>Attached is the scheduled {type} report <strong>{report.Name}</strong>.</p>";
            var fileName = $"{SanitizeFileName(report.Name)}-{now:yyyyMMdd}.{format}";

            foreach (var recipient in report.RecipientsCsv.Split(',',
                         StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
            {
                try
                {
                    await sender.SendWithAttachmentAsync(
                        recipient, subject, body, bytes, fileName, cancellationToken);
                }
                catch (Exception exception)
                {
                    error = AppendError(error, $"{recipient}: {exception.Message}");
                }
            }
        }

        await db.ScheduledReports
            .Where(x => x.Id == report.Id)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(x => x.LastRunAt, now)
                .SetProperty(x => x.LastError, error)
                .SetProperty(x => x.NextRunAt, error == null
                    ? now.AddDays(interval)
                    : now.AddHours(1)),
                cancellationToken);
    }

    private async Task RecordScheduledReportFailureAsync(
        ScheduledReport report, DateTime now, Exception exception,
        CancellationToken cancellationToken)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var entity = await db.ScheduledReports
                .FirstOrDefaultAsync(x => x.Id == report.Id, cancellationToken);
            if (entity is null) return;

            entity.LastError = Truncate(exception.Message, 2000);
            // If the short delivery lease is still active, release it so the next
            // sweep retries instead of skipping a whole interval.
            if (entity.NextRunAt > now && entity.NextRunAt <= now.AddMinutes(10))
            {
                entity.NextRunAt = now;
            }
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (Exception recordException)
        {
            _logger.LogWarning(recordException,
                "Could not record the failure for scheduled report {Id}.", report.Id);
        }
    }

    private static string AppendError(string? existing, string addition)
    {
        var combined = string.IsNullOrEmpty(existing) ? addition : $"{existing}; {addition}";
        return Truncate(combined, 2000);
    }

    private static string Truncate(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..maxLength];

    private static string SanitizeFileName(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var cleaned = new string(name.Select(c => invalid.Contains(c) ? '_' : c).ToArray());
        return cleaned.Length <= 100 ? cleaned : cleaned[..100];
    }

    /// <summary>Resolve once and pin the socket to that IP so a zero-TTL DNS
    /// rebind cannot redirect the signed request to an internal endpoint.</summary>
    private static async Task<HttpClient> CreatePinnedClient(string url, CancellationToken cancellationToken)
    {
        var uri = new Uri(url);
        var isDevelopment = !string.Equals(
            Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT"),
            "Production", StringComparison.OrdinalIgnoreCase);
        var address = (await Dns.GetHostAddressesAsync(uri.Host, cancellationToken))
            .First(ip => WebhookUrlValidator.IsPublicAddress(ip) ||
                         (isDevelopment && IPAddress.IsLoopback(ip)));
        var handler = new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            ConnectCallback = async (context, token) =>
            {
                var socket = new Socket(address.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
                await socket.ConnectAsync(address, context.DnsEndPoint.Port, token);
                return new NetworkStream(socket, ownsSocket: true);
            }
        };
        return new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(10) };
    }

    private async Task DeliverOutboxAsync(
        IServiceProvider services, AppDbContext db, CancellationToken cancellationToken)
    {
        var pending = await db.OutboxMessages.AsNoTracking()
            .Where(x => x.ProcessedAt == null && x.Attempts < 5)
            .OrderBy(x => x.OccurredAt).Take(20).ToListAsync(cancellationToken);
        var webhooks = services.GetRequiredService<IWebhookRepository>();

        foreach (var message in pending)
        {
            try
            {
                if (!message.EventType.StartsWith("webhook:", StringComparison.OrdinalIgnoreCase))
                {
                    message.ProcessedAt = DateTime.UtcNow;
                    db.OutboxMessages.Update(message);
                    continue;
                }

                var eventType = message.EventType["webhook:".Length..];
                var targets = await webhooks.GetActiveForEventAsync(eventType, cancellationToken);
                foreach (var target in targets)
                {
                    // Re-check at delivery time to defeat DNS rebinding.
                    if (!WebhookUrlValidator.IsValid(target.Url))
                    {
                        _logger.LogWarning("Skipping unsafe webhook target {WebhookId}.", target.Id);
                        continue;
                    }
                    // Claim first: the unique index turns concurrent claims into
                    // a no-op for all but one worker, so the external POST happens once.
                    WebhookDelivery claim = new()
                    {
                        Id = Guid.NewGuid(),
                        TenantId = target.TenantId,
                        WebhookId = target.Id,
                        OutboxMessageId = message.Id,
                        EventType = eventType,
                        PayloadJson = message.PayloadJson.Length <= 4000
                            ? message.PayloadJson : message.PayloadJson[..4000],
                        AttemptedAt = DateTime.UtcNow
                    };
                    await db.WebhookDeliveries.AddAsync(claim, cancellationToken);
                    try
                    {
                        await db.SaveChangesAsync(cancellationToken);
                    }
                    catch (DbUpdateException)
                    {
                        db.Entry(claim).State = Microsoft.EntityFrameworkCore.EntityState.Detached;
                        // A previous attempt already claimed this target. Reuse
                        // the row and retry only if it has no recorded result.
                        var existing = await db.WebhookDeliveries.FirstOrDefaultAsync(
                            d => d.OutboxMessageId == message.Id && d.WebhookId == target.Id,
                            cancellationToken);
                        if (existing is null || existing.StatusCode.HasValue)
                        {
                            continue;
                        }
                        claim = existing;
                    }

                    using var http = await CreatePinnedClient(target.Url, cancellationToken);
                    var signature = _signer.Sign(message.PayloadJson, target.SecretHash);
                    using var request = new HttpRequestMessage(HttpMethod.Post, target.Url);
                    request.Content = new StringContent(message.PayloadJson, Encoding.UTF8, "application/json");
                    request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
                    request.Headers.Add("X-AssetTagBD-Event", eventType);
                    request.Headers.Add("X-AssetTagBD-Signature", signature);
                    // Receivers should dedupe retries by this stable idempotency key.
                    request.Headers.Add("X-AssetTagBD-Idempotency-Key", $"{message.Id}:{target.Id}");
                    request.Headers.Add("X-AssetTagBD-Delivery-Id", claim.Id.ToString());
                    using var response = await http.SendAsync(request, cancellationToken);
                    claim.StatusCode = (int)response.StatusCode;
                    claim.Success = response.IsSuccessStatusCode;
                    await db.SaveChangesAsync(cancellationToken);
                }
                message.ProcessedAt = DateTime.UtcNow;
                db.OutboxMessages.Update(message);
            }
            catch (Exception exception)
            {
                message.Attempts++;
                message.LastError = exception.Message.Length <= 2000 ? exception.Message : exception.Message[..2000];
                db.OutboxMessages.Update(message);
                _logger.LogWarning(exception, "Outbox message {Id} delivery failed.", message.Id);
            }
        }
        await db.SaveChangesAsync(cancellationToken);
    }
}
