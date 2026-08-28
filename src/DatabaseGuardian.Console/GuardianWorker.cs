using DatabaseGuardian.Core.Enums;
using DatabaseGuardian.Core.Extensions;
using DatabaseGuardian.Core.Interfaces;
using DatabaseGuardian.Core.Options;
using FluentResults;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace DatabaseGuardian.Console;

internal sealed class GuardianWorker(IDriftDetectionService driftDetectionService, INotificationService notificationService, IHostApplicationLifetime lifetime, IOptions<DriftDetectionOptions> options, ILogger<GuardianWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            var includeAllDefinitions = options.Value.IncludeAllDefinitions;
            var sinceDate = DateTimeOffset.UtcNow.AddDays(-1);

            if (includeAllDefinitions)
                logger.LogInformation("Checking for drift in include-all-definitions mode");
            else
                logger.LogInformation("Checking for drift since {SinceDate}", sinceDate.ToDefaultOutputString());

            var result = await driftDetectionService.CheckAsync(sinceDate, stoppingToken).ConfigureAwait(false);

            if (result.IsFailed)
            {
                foreach (var error in result.Errors)
                {
                    var exception = TryGetException(error);

                    if (exception is not null)
                        logger.LogError(exception, "Drift detection failed: {Error}", error.Message);
                    else
                        logger.LogError("Drift detection failed: {Error}", error.Message);
                }

                return;
            }

            var results = result.Value;
            logger.LogInformation("Drift detection complete — {Total} object(s) checked", results.Count);

            foreach (var item in results)
            {
                switch (item.Status)
                {
                    case ComparisonStatus.Match:
                        logger.LogInformation("{Object} — {Status}", item.Identifier, item.Status);
                        break;

                    case ComparisonStatus.NotChecked:
                        logger.LogInformation("{Object} — {Status}: skipped because LAST_ALTERED is before sinceDate", item.Identifier, item.Status);
                        break;

                    case ComparisonStatus.Modified:
                        logger.LogWarning("{Object} — {Status}: definition has drifted", item.Identifier, item.Status);
                        break;

                    case ComparisonStatus.Missing:
                        logger.LogWarning("{Object} — {Status}: object not found in Snowflake", item.Identifier, item.Status);
                        break;

                    case ComparisonStatus.Unexpected:
                        logger.LogWarning("{Object} — {Status}: object exists in Snowflake but not in source", item.Identifier, item.Status);
                        break;

                    case ComparisonStatus.Error:
                        logger.LogError("{Object} — {Status}: {ErrorMessage}", item.Identifier, item.Status, item.ErrorMessage);
                        break;

                    default:
                        logger.LogWarning("{Object} — unknown status {Status}", item.Identifier, item.Status);
                        break;
                }
            }

            var matched = results.Count(r => r.Status is ComparisonStatus.Match);
            var notChecked = results.Count(r => r.Status is ComparisonStatus.NotChecked);
            var drifted = results.Count(r => r.Status is ComparisonStatus.Modified or ComparisonStatus.Missing or ComparisonStatus.Unexpected);
            var errored = results.Count(r => r.Status is ComparisonStatus.Error);

            logger.LogInformation("Summary — matched: {Matched}, not checked: {NotChecked}, drifted: {Drifted}, errors: {Errored}", matched, notChecked, drifted, errored);

            await notificationService.SendSummaryAsync(results, sinceDate, stoppingToken).ConfigureAwait(false);

        }
        catch (OperationCanceledException)
        {
            logger.LogDebug("Guardian worker cancelled");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Unhandled exception in guardian worker");
        }
        finally
        {
            lifetime.StopApplication();
        }
    }

    private static Exception? TryGetException(IError error)
    {
        if (error is IExceptionalError exceptionalError)
            return exceptionalError.Exception;

        foreach (var reason in error.Reasons)
            if (reason is IExceptionalError nestedExceptionalError)
                return nestedExceptionalError.Exception;

        return null;
    }
}
