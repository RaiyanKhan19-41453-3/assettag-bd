using System.Security.Cryptography;
using AssetTagBD.Application.DTOs.Auth;
using Microsoft.Extensions.Hosting;

namespace AssetTagBD.API.Middleware;

/// <summary>
/// Cookie/BFF contract. Access and refresh cookies are HttpOnly; the CSRF
/// cookie is readable by the SPA so it can echo it in X-CSRF-Token. All three
/// are SameSite=Strict and Secure in production (or whenever TLS is in use).
/// </summary>
public static class AuthCookies
{
    public const string Access = "assettagbd.access";
    public const string Refresh = "assettagbd.refresh";
    public const string Csrf = "assettagbd.csrf";
    public const string CsrfHeader = "X-CSRF-Token";

    public static string NewCsrfToken() =>
        Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();

    public static void Set(HttpContext context, AuthResponseDto tokens, string csrfToken)
    {
        var secure = IsSecure(context);
        var path = "/";

        context.Response.Cookies.Append(Access, tokens.Token, new CookieOptions
        {
            HttpOnly = true,
            Secure = secure,
            SameSite = SameSiteMode.Strict,
            Path = path,
            Expires = new DateTimeOffset(tokens.ExpiresAt.ToUniversalTime())
        });

        context.Response.Cookies.Append(Refresh, tokens.RefreshToken, new CookieOptions
        {
            HttpOnly = true,
            Secure = secure,
            SameSite = SameSiteMode.Strict,
            Path = path,
            MaxAge = TimeSpan.FromDays(7)
        });

        context.Response.Cookies.Append(Csrf, csrfToken, new CookieOptions
        {
            HttpOnly = false,
            Secure = secure,
            SameSite = SameSiteMode.Strict,
            Path = path,
            MaxAge = TimeSpan.FromDays(7)
        });
    }

    public static void Clear(HttpContext context)
    {
        var secure = IsSecure(context);
        var options = new CookieOptions
        {
            HttpOnly = true,
            Secure = secure,
            SameSite = SameSiteMode.Strict,
            Path = "/",
            Expires = DateTimeOffset.UnixEpoch
        };

        context.Response.Cookies.Delete(Access, options);

        context.Response.Cookies.Delete(Refresh, options);

        // Deleting a cookie must match its original HttpOnly flag.
        context.Response.Cookies.Delete(Csrf, new CookieOptions
        {
            HttpOnly = false,
            Secure = secure,
            SameSite = SameSiteMode.Strict,
            Path = "/",
            Expires = DateTimeOffset.UnixEpoch
        });
    }

    private static bool IsSecure(HttpContext context)
    {
        var environment = context.RequestServices.GetRequiredService<IWebHostEnvironment>();
        return context.Request.IsHttps || environment.IsProduction();
    }
}
