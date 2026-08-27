using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using DatabaseGuardian.Core.Interfaces;
using DatabaseGuardian.GitHub.Options;

namespace DatabaseGuardian.GitHub.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddGithub(this IServiceCollection services, IConfigurationSection section)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(section);

        services.Configure<GitHubOptions>(section);
        services.AddTransient<IExpectedObjectProvider, GitHubExpectedObjectProvider>();

        return services;
    }
}
