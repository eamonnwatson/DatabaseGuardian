using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SecretStore.Extensions.Configuration;
using Serilog;
using Serilog.Events;
using SnowflakeGuardian.Console.Logging;
using SnowflakeGuardian.Core.Extensions;
using SnowflakeGuardian.Core.Options;
using SnowflakeGuardian.GitHub.Extensions;
using SnowflakeGuardian.Notification.Extensions;
using SnowflakeGuardian.Snowflake.Extensions;
using System.CommandLine;

namespace SnowflakeGuardian.Console;

internal sealed class GuardianCommand : RootCommand
{
    private readonly Option<FileInfo> secretFileOption = new("--secretfile", "-sf") { Description = "Path to the secret store file", DefaultValueFactory = parseResult => new FileInfo(Environment.GetEnvironmentVariable("SECRETSTORE_PATH") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".secretstore")) };
    private readonly Option<string?> secretPasswordOption = new("--secretpassword", "-sp") { Description = "Password for the secret store", DefaultValueFactory = parseResult => Environment.GetEnvironmentVariable("SECRETSTORE_PASSWORD") };
    private readonly Option<bool> includeAllDefinitionsOption = new("--include-all-definitions", "-iad") { Description = "Include definitions for all objects, not only those altered since the since-date" };
    private readonly Option<bool> verboseOption = new("--verbose", "-v") { Description = "Enable verbose logging (debug level)" };

    internal GuardianCommand(string[] args) : base("SnowflakeGuardian — manages Snowflake access via GitHub workflows")
    {
        Add(secretFileOption);
        Add(secretPasswordOption);
        Add(includeAllDefinitionsOption);
        Add(verboseOption);

        SetAction(async (parseResult, cancellationToken) =>
        {
            var isVerbose = parseResult.GetValue(verboseOption);

        #if DEBUG
            isVerbose = true;
        #endif

            if (isVerbose)
            {
                Log.Logger = new LoggerConfiguration()
                    .MinimumLevel.Debug()
                    .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
                    .WriteTo.Console(outputTemplate: "{Timestamp:HH:mm:ss} [{Level:u3}] [{ShortSourceContext}] {Message:lj}{NewLine}{Exception}")
                    .Enrich.FromLogContext()
                    .Enrich.With(new ShortSourceContextEnricher())
                    .CreateLogger();
            }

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
                .AddSnowflakeGuardian(builder.Configuration.GetConnectionString("Snowflake-Test"))
                .AddSnowflakeGuardianGitHub(builder.Configuration.GetSection("GitHub"))
                .AddSnowflakeGuardianNotification(builder.Configuration.GetSection("Notification"))
                .Configure<DriftDetectionOptions>(o => o.IncludeAllDefinitions = includeAllDefinitions)
                .AddHostedService<GuardianWorker>();

            builder.Services.AddSerilog();

            logger.LogDebug("Starting SnowflakeGuardian host");
            await builder.Build().RunAsync(cancellationToken).ConfigureAwait(false);
        });
    }
}
