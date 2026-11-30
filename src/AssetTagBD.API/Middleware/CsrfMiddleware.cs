using System.Security.Cryptography;
using System.Text;
using AssetTagBD.API.Models;

namespace AssetTagBD.API.Middleware;

/// <summary>
/// Double-submit CSRF guard for cookie-authenticated mutations. Bearer/API-key
/// clients are unaffected because they do not send the access cookie.
/// </summary>
public sealed class CsrfMiddleware
{
    private readonly RequestDelegate _next;

    public CsrfMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        if (!IsUnsafe(context.Request.Method) ||
            (!context.Request.Cookies.ContainsKey(AuthCookies.Access) &&
             !context.Request.Cookies.ContainsKey(AuthCookies.Refresh)) ||
            IsExempt(context.Request.Path.Value ?? string.Empty))
        {
            await _next(context);
            return;
        }

        var cookie = context.Request.Cookies[AuthCookies.Csrf] ?? string.Empty;
        var header = context.Request.Headers[AuthCookies.CsrfHeader].ToString();

        if (cookie.Length == 0 || header.Length == 0 || !Matches(cookie, header))
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            context.Response.ContentType = "application/json";
            await context.Response.WriteAsJsonAsync(new ErrorResponse(
                "CsrfFailed",
                "The CSRF cookie and X-CSRF-Token header do not match.",
                context.TraceIdentifier), cancellationToken: context.RequestAborted);
            return;
        }

        await _next(context);
    }

    private static bool IsUnsafe(string method) =>
        string.Equals(method, HttpMethods.Post, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(method, HttpMethods.Put, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(method, HttpMethods.Patch, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(method, HttpMethods.Delete, StringComparison.OrdinalIgnoreCase);

    private static bool IsExempt(string path) =>
        // Login has no session yet; logout only clears the local session and must
        // remain possible even after the CSRF cookie has been lost.
        path.EndsWith("/auth/cookie-login", StringComparison.OrdinalIgnoreCase) ||
        path.EndsWith("/auth/cookie-logout", StringComparison.OrdinalIgnoreCase) ||
        path.StartsWith("/api/auth/sso/", StringComparison.OrdinalIgnoreCase) ||
        path.StartsWith("/api/health", StringComparison.OrdinalIgnoreCase) ||
        path.StartsWith("/health", StringComparison.OrdinalIgnoreCase);

    private static bool Matches(string expected, string supplied)
    {
        var left = Encoding.UTF8.GetBytes(expected);
        var right = Encoding.UTF8.GetBytes(supplied);
        return left.Length == right.Length && CryptographicOperations.FixedTimeEquals(left, right);
    }
}
