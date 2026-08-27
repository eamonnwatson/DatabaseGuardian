using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SnowflakeGuardian.Core.Enums;
using SnowflakeGuardian.Core.Extensions;
using SnowflakeGuardian.Core.Interfaces;

namespace SnowflakeGuardian.Console;

internal sealed class GuardianWorker(IDriftDetectionService driftDetectionService, INotificationService notificationService, IHostApplicationLifetime lifetime, ILogger<GuardianWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            var sinceDate = DateTimeOffset.UtcNow.AddDays(-1);
            logger.LogInformation("Checking for drift since {SinceDate}", sinceDate.ToDefaultOutputString());

            var result = await driftDetectionService.CheckAsync(sinceDate, stoppingToken).ConfigureAwait(false);

            if (result.IsFailed)
            {
                foreach (var error in result.Errors)
                    logger.LogError("Drift detection failed: {Error}", error.Message);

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

            try
            {
                await notificationService.SendSummaryAsync(results, sinceDate, stoppingToken).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Failed to send drift notification email");
            }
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
}
