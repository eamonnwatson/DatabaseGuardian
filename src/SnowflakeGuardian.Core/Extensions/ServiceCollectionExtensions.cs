using Microsoft.Extensions.DependencyInjection;
using SnowflakeGuardian.Core.Comparison;
using SnowflakeGuardian.Core.Interfaces;
using SnowflakeGuardian.Core.Services;

namespace SnowflakeGuardian.Core.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddSnowflakeGuardianCore(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddTransient<IDefinitionNormalizer, SqlDefinitionNormalizer>();
        services.AddTransient<IDefinitionHasher, Sha256DefinitionHasher>();
        services.AddTransient<IDefinitionDiffer, TextDefinitionDiffer>();
        services.AddTransient<IDatabaseObjectComparer, DatabaseObjectComparer>();
        services.AddTransient<IDriftDetectionService, DriftDetectionService>();

        return services;
    }
}
