using System.Reflection;
using AssetTagBD.Application.Common.Behaviors;
using AssetTagBD.Application.Features.Assets;
using AssetTagBD.Application.Features.AuditCampaigns;
using FluentValidation;
using MediatR;
using Microsoft.Extensions.DependencyInjection;

namespace AssetTagBD.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        var assembly = Assembly.GetExecutingAssembly();

        services.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(assembly));
        services.AddValidatorsFromAssembly(assembly);
        services.AddTransient(typeof(IPipelineBehavior<,>), typeof(ValidationBehavior<,>));
        services.AddTransient(typeof(IPipelineBehavior<,>), typeof(AuditBehavior<,>));

        // Small collaborators injected into handlers by concrete type.
        services.AddTransient<AssetLookups>();
        services.AddTransient<AuditCampaignSummary>();

        return services;
    }
}
