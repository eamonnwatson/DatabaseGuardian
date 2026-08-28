using DatabaseGuardian.Core.Comparison;
using DatabaseGuardian.Core.Interfaces;
using DatabaseGuardian.Core.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace DatabaseGuardian.Core.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddCore(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddTransient<IDefinitionNormalizer,SqlDefinitionNormalizer>();
        services.AddTransient<IDefinitionHasher, Sha256DefinitionHasher>();
        services.AddTransient<IDefinitionDiffer, TextDefinitionDiffer>();
        services.AddTransient<IDatabaseObjectComparer, DatabaseObjectComparer>();
        services.AddTransient<IDriftDetectionService, DriftDetectionService>();

        return services;
    }
}
