using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SnowflakeGuardian.Core.Interfaces;
using SnowflakeGuardian.GitHub.Options;

namespace SnowflakeGuardian.GitHub.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddSnowflakeGuardianGitHub(this IServiceCollection services, Action<GitHubOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configure);

        services.Configure(configure);
        services.AddTransient<IExpectedObjectProvider, GitHubExpectedObjectProvider>();

        return services;
    }

    public static IServiceCollection AddSnowflakeGuardianGitHub(this IServiceCollection services, IConfigurationSection section)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(section);

        services.Configure<GitHubOptions>(section);
        services.AddTransient<IExpectedObjectProvider, GitHubExpectedObjectProvider>();

        return services;
    }
}
