using System.CommandLine;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SecretStore.Extensions.Configuration;
using Serilog;
using SnowflakeGuardian.Core.Enums;
using SnowflakeGuardian.Core.Extensions;
using SnowflakeGuardian.Core.Options;
using SnowflakeGuardian.GitHub.Extensions;
using SnowflakeGuardian.Notification.Extensions;
using SnowflakeGuardian.Snowflake.Extensions;

namespace SnowflakeGuardian.Console;

internal sealed class GuardianCommand : RootCommand
{
    private readonly Option<FileInfo> secretFileOption = new("--secretfile", "-sf") { Description = "Path to the secret store file", DefaultValueFactory = parseResult => new FileInfo(Environment.GetEnvironmentVariable("SECRETSTORE_PATH") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".secretstore")) };
    private readonly Option<string?> secretPasswordOption = new("--secretpassword", "-sp") { Description = "Password for the secret store", DefaultValueFactory = parseResult => Environment.GetEnvironmentVariable("SECRETSTORE_PASSWORD") };
    private readonly Option<bool> includeAllDefinitionsOption = new("--include-all-definitions", "-iad") { Description = "Include definitions for all objects, not only those altered since the since-date" };

    internal GuardianCommand(string[] args) : base("SnowflakeGuardian — manages Snowflake access via GitHub workflows")
    {
        Add(secretFileOption);
        Add(secretPasswordOption);
        Add(includeAllDefinitionsOption);

        SetAction(async (parseResult, cancellationToken) =>
        {
            using var loggerFactory = LoggerFactory.Create(logging => logging.AddSerilog(Log.Logger, dispose: false));
            var logger = loggerFactory.CreateLogger<GuardianCommand>();

            logger.LogInformation("Starting SnowflakeGuardian v{Version}", typeof(GuardianCommand).Assembly.GetName().Version);

            var secretFile = parseResult.GetRequiredValue(secretFileOption);
            var secretPassword = parseResult.GetValue(secretPasswordOption);
            var includeAllDefinitions = parseResult.GetValue(includeAllDefinitionsOption);

            logger.LogDebug("Command arguments parsed. Secret file path: {SecretFilePath}", secretFile.FullName);

            if (!secretFile.Exists)
            {
                logger.LogError("Secret file not found: {Path}", secretFile.FullName);
                return;
            }

            if (string.IsNullOrWhiteSpace(secretPassword))
            {
                logger.LogWarning("No secret password provided — use --secretpassword / -sp to provide one");
                return;
            }

            logger.LogDebug("Creating host builder");
            var builder = Host.CreateApplicationBuilder(args);

            logger.LogDebug("Adding secret store configuration source");
            builder.Configuration.AddSecretStore(secretFile.FullName, secretPassword);

            logger.LogDebug("Registering application services");
            builder.Services
                .AddSnowflakeGuardianCore()
                .AddSnowflakeGuardian(s => s.ConnectionString = builder.Configuration.GetConnectionString("Snowflake-Test") ?? throw new InvalidOperationException("Snowflake connection string not found"))
                .AddSnowflakeGuardianGitHub(c =>
                {
                    c.RepositoryOwner = builder.Configuration["GITHUB_OWNER"] ?? throw new InvalidOperationException("GitHub owner not found");
                    c.RepositoryName = builder.Configuration["GITHUB_REPO"] ?? throw new InvalidOperationException("GitHub repository not found");
                    c.PersonalAccessToken = builder.Configuration["GITHUB_TOKEN"] ?? throw new InvalidOperationException("GitHub token not found");
                    c.Databases = ["CXONEDEDICATED"];
                    c.ObjectTypes = [DatabaseObjectType.Procedure];
                })
                .AddSnowflakeGuardianNotification(builder.Configuration.GetSection("Notification"))
                .Configure<DriftDetectionOptions>(o => o.IncludeAllDefinitions = includeAllDefinitions)
                .AddHostedService<GuardianWorker>();

            builder.Services.AddSerilog();

            logger.LogDebug("Starting SnowflakeGuardian host");
            await builder.Build().RunAsync(cancellationToken).ConfigureAwait(false);
        });
    }
}
