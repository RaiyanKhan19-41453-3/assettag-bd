using System.Security.Claims;
using AssetTagBD.Application.Common.Interfaces;

namespace AssetTagBD.API.Services;

/// <summary>
/// Reads identity only from the authenticated ClaimsPrincipal populated by
/// JwtBearer. Unsigned token payloads are never parsed: doing so would let any
/// anonymous endpoint that touches ICurrentUserService become an auth bypass.
/// Background workers use ITenantOverride explicitly instead.
/// </summary>
public sealed class CurrentUserService : ICurrentUserService
{
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly ITenantOverride _tenantOverride;

    public CurrentUserService(IHttpContextAccessor httpContextAccessor, ITenantOverride tenantOverride)
    {
        _httpContextAccessor = httpContextAccessor;
        _tenantOverride = tenantOverride;
    }

    private ClaimsPrincipal? User => _httpContextAccessor.HttpContext?.User;

    public Guid? UserId
    {
        get
        {
            var value = User?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            return Guid.TryParse(value, out var id) ? id : null;
        }
    }

    public string? Email => User?.FindFirst(ClaimTypes.Email)?.Value;

    public string? Role => User?.FindFirst(ClaimTypes.Role)?.Value;

    public Guid? TenantId
    {
        get
        {
            var overrideId = _tenantOverride.TenantId;
            if (overrideId.HasValue) return overrideId;
            var value = User?.FindFirst("tenant_id")?.Value;
            return Guid.TryParse(value, out var id) ? id : null;
        }
    }

    public bool IsAuthenticated => User?.Identity?.IsAuthenticated == true;
}
