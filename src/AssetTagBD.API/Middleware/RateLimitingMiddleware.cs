using System.Security.Cryptography;
using System.Text;
using AssetTagBD.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace AssetTagBD.API.Middleware;

/// <summary>
/// Database-backed sliding fixed-window limiter. Unlike the old in-process
/// dictionary this works across replicas and survives restarts.
/// </summary>
public sealed class RateLimitingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly IServiceScopeFactory _scopeFactory;

    public RateLimitingMiddleware(RequestDelegate next, IServiceScopeFactory scopeFactory)
    {
        _next = next;
        _scopeFactory = scopeFactory;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var policy = GetPolicy(context.Request.Path.Value ?? string.Empty);
        if (policy is not null)
        {
            var identity = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
            var key = $"{policy.Value.Name}:{Hash(identity)}";
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var now = DateTime.UtcNow;
            var windowStart = now.AddMinutes(-policy.Value.WindowMinutes);

            var counts = await db.Database.SqlQuery<int>(
                $"""
                 WITH upsert AS (
                     INSERT INTO "RateLimitCounters" ("Id", "Key", "WindowStart", "Count")
                     VALUES ({Guid.NewGuid()}, {key}, {now}, 1)
                     ON CONFLICT ("Key") DO UPDATE
                         SET "Count" = CASE WHEN "RateLimitCounters"."WindowStart" < {windowStart}
                             THEN 1 ELSE "RateLimitCounters"."Count" + 1 END,
                             "WindowStart" = CASE WHEN "RateLimitCounters"."WindowStart" < {windowStart}
                             THEN {now} ELSE "RateLimitCounters"."WindowStart" END
                     RETURNING "Count" AS "Value"
                 )
                 SELECT "Value" FROM upsert;
                 """).ToListAsync(context.RequestAborted);

            if (counts.Count > 0 && counts[0] > policy.Value.Limit)
            {
                context.Response.StatusCode = StatusCodes.Status429TooManyRequests;
                context.Response.ContentType = "application/json";
                await context.Response.WriteAsJsonAsync(new
                {
                    code = "RateLimited",
                    message = "Too many requests. Please try again later.",
                    traceId = context.TraceIdentifier
                }, cancellationToken: context.RequestAborted);
                return;
            }
        }

        await _next(context);
    }

    private static (string Name, int Limit, int WindowMinutes)? GetPolicy(string path)
    {
        if (path.EndsWith("/auth/login", StringComparison.OrdinalIgnoreCase) ||
            path.EndsWith("/auth/cookie-login", StringComparison.OrdinalIgnoreCase))
            return ("login", 20, 5);
        if (path.StartsWith("/api/auth/signup-company", StringComparison.OrdinalIgnoreCase))
            return ("signup", 5, 60);
        if (path.StartsWith("/api/auth/forgot-password", StringComparison.OrdinalIgnoreCase))
            return ("forgot", 5, 60);
        if (path.StartsWith("/api/auth/reset-password", StringComparison.OrdinalIgnoreCase))
            return ("reset", 10, 60);
        if (path.StartsWith("/api/auth/verify-email/send", StringComparison.OrdinalIgnoreCase))
            return ("verify-send", 5, 60);
        if (path.StartsWith("/api/auth/verify-email", StringComparison.OrdinalIgnoreCase))
            return ("verify", 20, 60);
        if (path.StartsWith("/api/auth/register", StringComparison.OrdinalIgnoreCase))
            return ("invite", 30, 60);
        if (path.Contains("/assets/import", StringComparison.OrdinalIgnoreCase))
            return ("import", 20, 60);
        if (path.Contains("/audit-campaigns/") && path.EndsWith("/count", StringComparison.OrdinalIgnoreCase))
            return ("scan", 600, 1);
        return null;
    }

    private static string Hash(string value) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)))[..24];
}
