using System.Reflection;
using System.Text.Json;
using AssetTagBD.Application.Common.Interfaces;
using AssetTagBD.Application.Common.Models;
using MediatR;

namespace AssetTagBD.Application.Common.Behaviors;

/// <summary>
/// Records a snapshot after every successful mutating command. Auth commands
/// are excluded because their payloads contain secrets.
/// </summary>
public sealed class AuditBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    private static readonly HashSet<string> ExcludedCommands = new(StringComparer.OrdinalIgnoreCase)
    {
        "LoginCommand",
        "RegisterCommand",
        "CreateTenantCommand",
        "RefreshTokenCommand",
        "RevokeTokenCommand",
        "ForgotPasswordCommand",
        "ResetPasswordCommand",
        "VerifyEmailCommand",
        // Already written explicitly by the handler with a pseudonymised actor.
        "AnonymizeUserCommand"
    };

    private readonly IAuditWriter _audit;
    private readonly ICurrentUserService _currentUser;
    private readonly IUnitOfWork _unitOfWork;

    public AuditBehavior(IAuditWriter audit, ICurrentUserService currentUser, IUnitOfWork unitOfWork)
    {
        _audit = audit;
        _currentUser = currentUser;
        _unitOfWork = unitOfWork;
    }

    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        var isCommand = typeof(TRequest).Name.EndsWith("Command", StringComparison.Ordinal);

        // Retry serialization/deadlock/unique conflicts only when this pipeline
        // owns the transaction; nested joins must not commit/rollback outer work.
        const int maxAttempts = 3;
        for (var attempt = 1; ; attempt++)
        {
            var ownsTransaction = isCommand && _unitOfWork.CurrentTransaction is null;
            var transaction = ownsTransaction
                ? await _unitOfWork.BeginTransactionAsync(cancellationToken)
                : null;

            try
            {
                var response = await next();

                // Expected failures are NOT rolled back here: some commands (refresh
                // token replay) deliberately write security containment records while
                // returning a failure result. Individual handlers own rollback when needed.
                var name = typeof(TRequest).Name;
                var shouldAudit = name.EndsWith("Command", StringComparison.Ordinal) &&
                                  !ExcludedCommands.Contains(name) &&
                                  response is not IResultMarker { IsSuccess: false };

                if (shouldAudit)
                {
                    var properties = typeof(TRequest).GetProperties(BindingFlags.Public | BindingFlags.Instance);
                    var entityId = FindEntityId(properties, request) ?? FindResponseEntityId(response);
                    var action = name[..^"Command".Length];
                    await _audit.RecordAsync(new AuditRecord(
                        Action: action,
                        EntityType: EntityTypeFrom(action),
                        EntityId: entityId,
                        Details: BuildDetails(properties, request)),
                        cancellationToken);
                }

                if (ownsTransaction && transaction is not null)
                {
                    await transaction.CommitAsync(cancellationToken);
                }
                return response;
            }
            catch (Exception ex) when (ownsTransaction && attempt < maxAttempts &&
                                       _unitOfWork.IsSerializationFailure(ex))
            {
                if (transaction is not null)
                {
                    try { await transaction.RollbackAsync(cancellationToken); } catch { }
                    try { await transaction.DisposeAsync(); } catch { }
                }
                _unitOfWork.ClearTrackedChanges();
                continue;
            }
            catch
            {
                if (ownsTransaction && transaction is not null)
                {
                    try { await transaction.RollbackAsync(cancellationToken); } catch { }
                    try { await transaction.DisposeAsync(); } catch { }
                }
                throw;
            }
            finally
            {
                // Dispose is idempotent-ish here; catches swallow disposal errors.
                if (ownsTransaction && transaction is not null)
                {
                    try { await transaction.DisposeAsync(); } catch { }
                }
            }
        }
    }

    private static Guid? FindEntityId(PropertyInfo[] properties, object request)
    {
        var candidates = properties.Where(property =>
            property.PropertyType == typeof(Guid) || property.PropertyType == typeof(Guid?));

        var chosen = candidates.FirstOrDefault(property => property.Name == "Id")
            ?? candidates.FirstOrDefault(property => property.Name.EndsWith("Id", StringComparison.Ordinal));

        if (chosen is null) return null;

        var value = chosen.GetValue(request);
        return value is Guid guid ? guid : null;
    }

    private static string EntityTypeFrom(string action)
    {
        string[] verbs =
        [
            "Create", "Update", "Delete", "Assign", "Return", "Report", "Resolve", "Import",
            "Dispose", "Transfer", "Approve", "Reject", "Fulfill", "Complete", "Cancel",
            "Record", "Start", "Generate", "Schedule", "Issue", "Verify", "Revoke", "Upload",
            "Save", "Mark", "Add", "Remove", "Enroll", "Disable"
        ];
        foreach (var verb in verbs)
        {
            if (action.StartsWith(verb, StringComparison.Ordinal) && action.Length > verb.Length)
            {
                return action[verb.Length..];
            }
        }
        return action;
    }

    private static Guid? FindResponseEntityId(object? response)
    {
        if (response is null) return null;

        var responseType = response.GetType();
        var value = responseType.GetProperty("Value")?.GetValue(response) ?? response;
        var idProperty = value.GetType().GetProperty("Id");

        if (idProperty is null ||
            (idProperty.PropertyType != typeof(Guid) && idProperty.PropertyType != typeof(Guid?)))
        {
            return null;
        }

        return idProperty.GetValue(value) is Guid guid ? guid : null;
    }

    /// <summary>
    /// Allowlist, not a blocklist. Anything not explicitly named here (signature
    /// payloads, API key material, webhook secrets, file bytes, TOTP secrets) can
    /// never reach the append-only audit log.
    /// </summary>
    private static readonly HashSet<string> SafeProperties = new(StringComparer.OrdinalIgnoreCase)
    {
        "Id", "AssetId", "AssetTag", "Category", "Status", "PurchaseDate", "WarrantyExpiryDate",
        "DueDate", "NeededBy", "IntervalDays", "CountedAt", "CampaignId", "WebhookId",
        "ScheduleId", "VendorId", "LocationId", "DepartmentId", "RequestedByUserId",
        "ReviewedByUserId", "AssignedToUserId", "AssignedByUserId", "ToUserId", "SizeBytes",
        "PageNumber", "PageSize", "SortBy", "Descending", "IsActive", "IsRead", "IsShared",
        "PurchaseCost", "UsefulLifeMonths", "FieldType", "DefinitionId", "FromStatus",
        "ToStatus", "AssetRequestId"
    };

    private static string? BuildDetails(PropertyInfo[] properties, object request)
    {
        var safe = new Dictionary<string, object?>();

        foreach (var property in properties)
        {
            if (!SafeProperties.Contains(property.Name)) continue;

            var type = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;
            var isSimple = type.IsPrimitive || type.IsEnum ||
                           type == typeof(string) || type == typeof(Guid) || type == typeof(DateTime) ||
                           type == typeof(decimal);

            if (isSimple)
            {
                safe[property.Name] = property.GetValue(request);
            }
        }

        if (safe.Count == 0) return null;

        var json = JsonSerializer.Serialize(safe);
        if (json.Length <= 4000) return json;
        var truncated = json[..4000];
        while (truncated.Length > 0 && char.IsHighSurrogate(truncated[^1]))
        {
            truncated = truncated[..^1];
        }
        return truncated;
    }
}
