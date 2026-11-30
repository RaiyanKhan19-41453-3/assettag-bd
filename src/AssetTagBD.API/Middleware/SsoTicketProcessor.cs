using System.Security.Claims;
using AssetTagBD.Application.Features.Auth;
using AssetTagBD.Domain.Enums;
using AssetTagBD.Infrastructure.Identity;
using MediatR;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace AssetTagBD.API.Middleware;

/// <summary>
/// Turns a validated OIDC ticket into the application's normal tokens/cookies.
/// Invoked from the OpenIdConnect handler's OnTicketReceived event, which owns
/// the callback path and validates state, nonce, code and ID token first.
/// </summary>
public static class SsoTicketProcessor
{
    public const string Scheme = "oidc";
    public const string CallbackPath = "/api/auth/sso/oidc/callback";
    public const string TenantProperty = "tenant";

    public static async Task ProcessAsync(TicketReceivedContext context)
    {
        // Stop the remote handler from issuing its own sign-in cookie; this
        // flow uses the app's JWT access/refresh cookies exclusively.
        context.HandleResponse();

        var settings = context.HttpContext.RequestServices
            .GetRequiredService<IOptions<SsoSettings>>().Value;
        var mediator = context.HttpContext.RequestServices.GetRequiredService<IMediator>();

        var principal = context.Principal;
        var subject = Find(principal, "sub", ClaimTypes.NameIdentifier)?.Trim();
        var email = Find(principal, "email", ClaimTypes.Email)?.Trim();
        var fullName = Find(principal, "name", ClaimTypes.Name)?.Trim();

        var emailVerified = principal?.Claims.Any(claim =>
            claim.Type.EndsWith("email_verified", StringComparison.OrdinalIgnoreCase) &&
            string.Equals(claim.Value, "true", StringComparison.OrdinalIgnoreCase)) == true;

        Guid? tenantId = null;
        if (context.Properties?.Items.TryGetValue(TenantProperty, out var stored) == true &&
            Guid.TryParse(stored, out var parsed))
        {
            tenantId = parsed;
        }
        // Never trust tenant from the callback query: it is client-controlled
        // and would allow provisioning into any active tenant.

        var result = await mediator.Send(new SsoSignInCommand(
            Provider: "oidc",
            Subject: subject ?? string.Empty,
            Email: email,
            FullName: fullName,
            EmailVerified: emailVerified,
            AutoProvision: settings.AutoProvision,
            TenantId: tenantId), context.HttpContext.RequestAborted);

        if (!result.IsSuccess)
        {
            var error = Uri.EscapeDataString(result.Error.Code);
            context.Response.Redirect($"/login?ssoError={error}");
            return;
        }

        AuthCookies.Set(context.HttpContext, result.Value!, AuthCookies.NewCsrfToken());

        var destination = result.Value!.User.Role == UserRole.Employee ? "/my-assets" : "/dashboard";
        context.Response.Redirect(destination);
    }

    private static string? Find(ClaimsPrincipal? principal, params string[] types)
    {
        if (principal is null) return null;
        foreach (var type in types)
        {
            var value = principal.FindFirst(type)?.Value;
            if (!string.IsNullOrWhiteSpace(value)) return value;
        }
        return null;
    }
}
