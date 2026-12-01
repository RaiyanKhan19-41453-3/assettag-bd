using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using AssetTagBD.Application.Common.Interfaces;
using AssetTagBD.Infrastructure.Persistence;
using Microsoft.Extensions.Primitives;

namespace AssetTagBD.API.Middleware;

/// <summary>
/// Allows machine-to-machine callers to authenticate with a hashed API key.
/// The key owner's tenant and role are resolved from the database, never from
/// the request, so a revoked key or changed role takes effect immediately.
/// </summary>
public sealed class ApiKeyAuthMiddleware
{
    public const string HeaderName = "X-Api-Key";

    private readonly RequestDelegate _next;
    private readonly IServiceScopeFactory _scopeFactory;

    public ApiKeyAuthMiddleware(RequestDelegate next, IServiceScopeFactory scopeFactory)
    {
        _next = next;
        _scopeFactory = scopeFactory;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        if (!context.Request.Headers.TryGetValue(HeaderName, out StringValues values) ||
            values.Count == 0 || string.IsNullOrWhiteSpace(values[0]))
        {
            await _next(context);
            return;
        }

        var hash = Convert.ToHexString(
            SHA256.HashData(Encoding.UTF8.GetBytes(values[0]!))).ToLowerInvariant();

        using var scope = _scopeFactory.CreateScope();
        var keys = scope.ServiceProvider.GetRequiredService<IApiKeyRepository>();
        var users = scope.ServiceProvider.GetRequiredService<IUserRepository>();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var key = await keys.GetByHashAsync(hash, context.RequestAborted);
        if (key is null || key.RevokedAt.HasValue ||
            (key.ExpiresAt.HasValue && key.ExpiresAt.Value <= DateTime.UtcNow))
        {
            await RejectAsync(context);
            return;
        }

        if (key.IsReadonly && !HttpMethods.IsGet(context.Request.Method) &&
            !HttpMethods.IsHead(context.Request.Method) && !HttpMethods.IsOptions(context.Request.Method))
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            context.Response.ContentType = "application/json";
            await context.Response.WriteAsJsonAsync(new
            {
                code = "Forbidden",
                message = "This API key is read-only.",
                traceId = context.TraceIdentifier
            }, cancellationToken: context.RequestAborted);
            return;
        }

        var user = await users.GetByIdForAuthAsync(key.CreatedByUserId, context.RequestAborted);
        if (user is null || !user.Tenant.IsActive || !user.IsActive)
        {
            await RejectAsync(context);
            return;
        }

        key.LastUsedAt = DateTime.UtcNow;
        keys.Update(key);
        await db.SaveChangesAsync(context.RequestAborted);

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Email, user.Email),
            new(ClaimTypes.Name, user.FullName),
            new(ClaimTypes.Role, user.Role.ToString()),
            new("tenant_id", user.TenantId.ToString()),
            new("token_version", user.TokenVersion.ToString())
        };
        context.User = new ClaimsPrincipal(new ClaimsIdentity(claims, "ApiKey"));
        await _next(context);
    }

    private static async Task RejectAsync(HttpContext context)
    {
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        context.Response.ContentType = "application/json";
        await context.Response.WriteAsJsonAsync(new
        {
            code = "Unauthorized",
            message = "The API key is invalid or revoked.",
            traceId = context.TraceIdentifier
        }, cancellationToken: context.RequestAborted);
    }
}
