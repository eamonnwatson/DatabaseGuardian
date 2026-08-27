using Microsoft.Extensions.DependencyInjection;
using SnowflakeGuardian.Core.Interfaces;
using SnowflakeGuardian.Snowflake.Options;

namespace SnowflakeGuardian.Snowflake.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddSnowflakeGuardian(this IServiceCollection services, string? connectionString)
    {
        ArgumentNullException.ThrowIfNull(connectionString);

        services.Configure<SnowflakeOptions>(o => o.ConnectionString = connectionString);
        services.AddTransient<IActualObjectProvider, SnowflakeActualObjectProvider>();

        return services;
    }
}
