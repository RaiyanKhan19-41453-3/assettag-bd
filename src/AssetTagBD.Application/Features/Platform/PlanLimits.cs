using AssetTagBD.Application.Common.Interfaces;
using Microsoft.Extensions.DependencyInjection;

namespace AssetTagBD.Application.Features.Platform;

/// <summary>
/// Resolves the tenant's commercial limits for quota checks. The plan repository
/// is resolved through IServiceProvider on purpose: callers that only register
/// the core repositories still get the safe Starter defaults, while production
/// (which registers the full platform surface) enforces the configured plan.
/// </summary>
internal static class PlanLimits
{
    internal const int DefaultMaxUsers = 25;
    internal const int DefaultMaxAssets = 250;

    internal static async Task<(int MaxUsers, int MaxAssets)> ResolveAsync(
        IServiceProvider services, CancellationToken cancellationToken = default)
    {
        var repository = services.GetService<ITenantPlanRepository>();
        var plan = repository is null ? null : await repository.GetCurrentAsync(cancellationToken);
        return (plan?.MaxUsers ?? DefaultMaxUsers, plan?.MaxAssets ?? DefaultMaxAssets);
    }
}
