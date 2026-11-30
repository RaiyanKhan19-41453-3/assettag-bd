using AssetTagBD.API.Middleware;
using AssetTagBD.API.Models;
using AssetTagBD.Application.Common.Interfaces;
using AssetTagBD.Application.Common.Models;
using AssetTagBD.Application.Features.Auth;
using AssetTagBD.Infrastructure.Identity;
using MediatR;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace AssetTagBD.API.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController : ApiControllerBase
{
    private readonly IMediator _mediator;
    private readonly ITenantRepository _tenants;
    private readonly IOptions<SsoSettings> _sso;

    public AuthController(IMediator mediator, ITenantRepository tenants, IOptions<SsoSettings> sso)
    {
        _mediator = mediator;
        _tenants = tenants;
        _sso = sso;
    }

    /// <summary>Public company sign-up: creates a tenant and its first SuperAdmin.</summary>
    [HttpPost("signup-company")]
    [AllowAnonymous]
    public async Task<IActionResult> SignupCompany([FromBody] CreateTenantCommand command) =>
        ToActionResult(await _mediator.Send(command));

    /// <summary>Invites a user into the caller's tenant. Tenant SuperAdmin only.</summary>
    [HttpPost("register")]
    [Authorize(Roles = "SuperAdmin")]
    public async Task<IActionResult> Register([FromBody] RegisterCommand command) =>
        ToActionResult(await _mediator.Send(command));

    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<IActionResult> Login([FromBody] LoginCommand command) =>
        ToActionResult(await _mediator.Send(command));

    [HttpPost("refresh")]
    [AllowAnonymous]
    public async Task<IActionResult> Refresh([FromBody] RefreshTokenCommand command) =>
        ToActionResult(await _mediator.Send(command));

    [HttpPost("revoke")]
    [AllowAnonymous]
    public async Task<IActionResult> Revoke([FromBody] RevokeTokenCommand command) =>
        ToActionResult(await _mediator.Send(command));

    // ---- Cookie/BFF endpoints. The JSON token endpoints above stay intact for
    // API clients; these set HttpOnly cookies for a browser SPA instead. ----

    [HttpPost("cookie-login")]
    [AllowAnonymous]
    public async Task<IActionResult> CookieLogin(
        [FromBody] LoginCommand command, CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(command, cancellationToken);
        if (result.IsFailure) return ToErrorResult(result.Error);

        AuthCookies.Set(HttpContext, result.Value!, AuthCookies.NewCsrfToken());
        return Ok(result.Value!.User);
    }

    [HttpPost("cookie-refresh")]
    [AllowAnonymous]
    public async Task<IActionResult> CookieRefresh(CancellationToken cancellationToken)
    {
        var rawToken = Request.Cookies[AuthCookies.Refresh];
        if (string.IsNullOrWhiteSpace(rawToken))
        {
            return Unauthorized(new ErrorResponse(
                "Unauthorized", "The refresh cookie is missing.",
                HttpContext.TraceIdentifier));
        }

        var result = await _mediator.Send(new RefreshTokenCommand(rawToken), cancellationToken);
        if (result.IsFailure) return ToErrorResult(result.Error);

        // Keep the CSRF token stable across refreshes: other tabs and in-flight
        // requests hold the old value and would otherwise fail with 403.
        var csrf = Request.Cookies[AuthCookies.Csrf] ?? AuthCookies.NewCsrfToken();
        AuthCookies.Set(HttpContext, result.Value!, csrf);
        return Ok(result.Value!.User);
    }

    [HttpPost("cookie-logout")]
    [AllowAnonymous]
    public async Task<IActionResult> CookieLogout(CancellationToken cancellationToken)
    {
        try
        {
            var rawToken = Request.Cookies[AuthCookies.Refresh];
            if (!string.IsNullOrWhiteSpace(rawToken))
            {
                // Logout is idempotent: an already-rotated token must still
                // clear the browser cookies.
                await _mediator.Send(new RevokeTokenCommand(rawToken), cancellationToken);
            }
        }
        finally
        {
            AuthCookies.Clear(HttpContext);
        }

        return Ok(true);
    }

    // ---- Lightweight email verification (schema-free, config-gated). ----

    [HttpPost("verify-email/send")]
    [AllowAnonymous]
    public async Task<IActionResult> SendVerifyEmail(
        [FromBody] SendVerifyEmailCommand command, CancellationToken cancellationToken) =>
        ToActionResult(await _mediator.Send(command, cancellationToken));

    [HttpPost("verify-email/confirm")]
    [AllowAnonymous]
    public async Task<IActionResult> ConfirmVerifyEmail(
        [FromBody] VerifyEmailCommand command, CancellationToken cancellationToken) =>
        ToActionResult(await _mediator.Send(command, cancellationToken));

    [HttpPost("forgot-password")]
    [AllowAnonymous]
    public async Task<IActionResult> ForgotPassword([FromBody] ForgotPasswordCommand command) =>
        ToActionResult(await _mediator.Send(command));

    [HttpPost("reset-password")]
    [AllowAnonymous]
    public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordCommand command) =>
        ToActionResult(await _mediator.Send(command));

    [HttpGet("me")]
    [Authorize]
    public async Task<IActionResult> Me(CancellationToken cancellationToken) =>
        ToActionResult(await _mediator.Send(new GetCurrentUserQuery(), cancellationToken));

    [HttpPost("two-factor/enroll")]
    [Authorize]
    public async Task<IActionResult> EnrollTwoFactor(CancellationToken cancellationToken) =>
        ToActionResult(await _mediator.Send(new EnrollTwoFactorCommand(), cancellationToken));

    [HttpPost("two-factor/verify")]
    [Authorize]
    public async Task<IActionResult> VerifyTwoFactor(
        [FromBody] VerifyTwoFactorCommand command, CancellationToken cancellationToken) =>
        ToActionResult(await _mediator.Send(command, cancellationToken));

    [HttpPost("two-factor/disable")]
    [Authorize]
    public async Task<IActionResult> DisableTwoFactor(
        [FromBody] DisableTwoFactorCommand command, CancellationToken cancellationToken) =>
        ToActionResult(await _mediator.Send(command, cancellationToken));

    /// <summary>
    /// Starts a generic OIDC challenge when configured. With no configuration
    /// this keeps the previous explicit 501 response.
    /// </summary>
    [HttpGet("sso/{provider}/start")]
    [AllowAnonymous]
    public async Task<IActionResult> SsoStart(
        string provider, [FromQuery] string? tenant, CancellationToken cancellationToken)
    {
        var settings = _sso.Value;
        if (!string.Equals(provider, SsoTicketProcessor.Scheme, StringComparison.OrdinalIgnoreCase))
        {
            return NotImplemented($"SSO provider '{provider}' is not supported. " + SsoRequirement);
        }

        if (!settings.IsConfigured)
        {
            return NotImplemented(
                "SSO is not configured. Set Sso:Enabled=true and configure Sso:Authority, " +
                "Sso:ClientId and Sso:ClientSecret (or Sso:ClientSecret_FILE). " + SsoRequirement);
        }

        Guid? tenantId = null;
        if (Guid.TryParse(tenant, out var parsedTenant))
        {
            var tenantEntity = await _tenants.GetByIdAsync(parsedTenant, cancellationToken);
            if (tenantEntity is null || !tenantEntity.IsActive)
            {
                return BadRequest(new ErrorResponse(
                    "BadRequest", "The tenant for this SSO sign-in is unknown or inactive.",
                    HttpContext.TraceIdentifier));
            }

            tenantId = parsedTenant;
        }
        else if (settings.AutoProvision)
        {
            return BadRequest(new ErrorResponse(
                "BadRequest",
                "A valid tenant query parameter is required for SSO account creation.",
                HttpContext.TraceIdentifier));
        }

        var properties = new AuthenticationProperties
        {
            RedirectUri = SsoTicketProcessor.CallbackPath
        };
        if (tenantId.HasValue)
        {
            properties.Items[SsoTicketProcessor.TenantProperty] = tenantId.Value.ToString();
        }

        return Challenge(properties, SsoTicketProcessor.Scheme);
    }

    /// <summary>
    /// When OIDC is configured the registered handler intercepts this exact
    /// path, validates state/nonce/code/ID token and completes sign-in via
    /// SsoTicketProcessor. Unconfigured providers keep the 501 behaviour.
    /// </summary>
    [HttpGet("sso/{provider}/callback")]
    [AllowAnonymous]
    public async Task<IActionResult> SsoCallback(
        string provider,
        [FromQuery] string? code,
        [FromQuery] string? state,
        CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(
            new SsoCallbackQuery(provider, code, state), cancellationToken);
        return SsoResult(result);
    }

    private const string SsoRequirement =
        "Only the generic 'oidc' provider is implemented.";

    private IActionResult NotImplemented(string message) =>
        StatusCode(StatusCodes.Status501NotImplemented,
            new ErrorResponse("NotImplemented", message, HttpContext.TraceIdentifier));

    private IActionResult SsoResult(Result<string> result) =>
        result.IsSuccess
            ? ToActionResult(result)
            : ToErrorResult(result.Error);
}
