using Microsoft.Extensions.DependencyInjection;
using SnowflakeGuardian.Core.Interfaces;
using SnowflakeGuardian.Snowflake.Options;

namespace SnowflakeGuardian.Snowflake.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddSnowflakeGuardian(this IServiceCollection services, Action<SnowflakeOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configure);

        services.Configure(configure);
        services.AddTransient<IActualObjectProvider, SnowflakeActualObjectProvider>();

        return services;
    }
}
