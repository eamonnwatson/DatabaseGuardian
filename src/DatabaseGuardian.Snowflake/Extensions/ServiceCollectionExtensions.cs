using DatabaseGuardian.Core.Interfaces;
using DatabaseGuardian.Snowflake.Options;
using Microsoft.Extensions.DependencyInjection;

namespace DatabaseGuardian.Snowflake.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddSnowflake(this IServiceCollection services, string? connectionString)
    {
        ArgumentNullException.ThrowIfNull(connectionString);

        services.Configure<SnowflakeOptions>(o => o.ConnectionString = connectionString);
        services.AddTransient<IActualObjectProvider, SnowflakeActualObjectProvider>();

        return services;
    }
}
