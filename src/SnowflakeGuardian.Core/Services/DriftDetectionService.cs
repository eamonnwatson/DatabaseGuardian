using FluentResults;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SnowflakeGuardian.Core.Enums;
using SnowflakeGuardian.Core.Interfaces;
using SnowflakeGuardian.Core.Models;
using SnowflakeGuardian.Core.Options;

namespace SnowflakeGuardian.Core.Services;

internal sealed class DriftDetectionService(IExpectedObjectProvider expectedObjectProvider, IActualObjectProvider actualObjectProvider, IDatabaseObjectComparer comparer, IOptions<DriftDetectionOptions> options, ILogger<DriftDetectionService> logger) : IDriftDetectionService
{
    private readonly IExpectedObjectProvider expectedProvider = expectedObjectProvider ?? throw new ArgumentNullException(nameof(expectedObjectProvider));
    private readonly IActualObjectProvider actualProvider = actualObjectProvider ?? throw new ArgumentNullException(nameof(actualObjectProvider));
    private readonly IDatabaseObjectComparer databaseObjectComparer = comparer ?? throw new ArgumentNullException(nameof(comparer));
    private readonly DriftDetectionOptions driftDetectionOptions = options?.Value ?? throw new ArgumentNullException(nameof(options));
    private readonly ILogger<DriftDetectionService> logger = logger;

    public async Task<Result<IReadOnlyCollection<ComparisonResult>>> CheckAsync(DateTimeOffset sinceDate, CancellationToken cancellationToken = default)
    {
        var includeAllDefinitions = driftDetectionOptions.IncludeAllDefinitions;
        try
        {
            logger.LogInformation("Starting drift detection check since {SinceDate:O}", sinceDate);
            logger.LogDebug("Fetching expected objects from source provider");
            var expectedResult = await expectedProvider.GetObjectsAsync(cancellationToken).ConfigureAwait(false);

            if (expectedResult.IsFailed)
            {
                logger.LogError("Failed to fetch expected objects: {Errors}", string.Join("; ", expectedResult.Errors.Select(error => error.Message)));
                return Result.Fail<IReadOnlyCollection<ComparisonResult>>(expectedResult.Errors);
            }

            var expectedObjects = expectedResult.Value;
            logger.LogInformation("Retrieved {ExpectedCount} expected object(s)", expectedObjects.Count);

            logger.LogDebug("Fetching {ExpectedCount} actual Snowflake object(s) in a single batch", expectedObjects.Count);
            var actualBatchResult = await actualProvider
                .GetObjectsAsync(expectedObjects.Select(expected => expected.Identifier).ToArray(), sinceDate, includeAllDefinitions, cancellationToken)
                .ConfigureAwait(false);

            if (actualBatchResult.IsFailed)
            {
                logger.LogError("Failed to fetch actual Snowflake objects: {Errors}", string.Join("; ", actualBatchResult.Errors.Select(error => error.Message)));
                return Result.Fail<IReadOnlyCollection<ComparisonResult>>(actualBatchResult.Errors);
            }

            var actualObjectsByIdentifier = actualBatchResult.Value.ToDictionary(actual => actual.Identifier);
            var results = new List<ComparisonResult>(expectedObjects.Count);

            foreach (var expected in expectedObjects)
            {
                cancellationToken.ThrowIfCancellationRequested();

                try
                {
                    actualObjectsByIdentifier.TryGetValue(expected.Identifier, out var actualObject);

                    if (!includeAllDefinitions && actualObject is not null && !actualObject.IsAltered)
                    {
                        var skippedExpectedHash = ComputeExpectedHash(expected);
                        results.Add(new ComparisonResult(expected.Identifier, ComparisonStatus.NotChecked, skippedExpectedHash, null, null, null, actualObject.LastAltered, actualObject.LastAlteredBy));
                        continue;
                    }

                    logger.LogDebug("Comparing expected and actual definitions for {ObjectIdentifier}", expected.Identifier);
                    var comparisonResult = databaseObjectComparer.Compare(expected, actualObject);

                    if (comparisonResult.IsSuccess)
                    {
                        logger.LogDebug("Comparison completed for {ObjectIdentifier} with status {Status}", expected.Identifier, comparisonResult.Value.Status);
                        results.Add(comparisonResult.Value);
                        continue;
                    }

                    var expectedHash = ComputeExpectedHash(expected);
                    var errorMessage = string.Join("; ", comparisonResult.Errors.Select(error => error.Message));
                    logger.LogWarning("Comparison failed for {ObjectIdentifier}: {Error}", expected.Identifier, errorMessage);
                    results.Add(new ComparisonResult(expected.Identifier, ComparisonStatus.Error, expectedHash, null, null, errorMessage, null, null));
                }
                catch (Exception exception)
                {
                    var expectedHash = ComputeExpectedHash(expected);
                    logger.LogError(exception, "Unexpected error while processing {ObjectIdentifier}", expected.Identifier);
                    results.Add(new ComparisonResult(expected.Identifier, ComparisonStatus.Error, expectedHash, null, null, exception.Message, null, null));
                }
            }

            logger.LogInformation("Drift detection check completed with {ResultCount} result(s)", results.Count);
            return Result.Ok<IReadOnlyCollection<ComparisonResult>>(results);
        }
        catch (OperationCanceledException)
        {
            logger.LogDebug("Drift detection check was cancelled");
            throw;
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Drift detection check failed unexpectedly");
            return Result.Fail<IReadOnlyCollection<ComparisonResult>>(exception.Message);
        }
    }

    private string ComputeExpectedHash(ExpectedDatabaseObject expected)
    {
        if (expected.Definition is null)
            return "unavailable";

        var comparisonResult = databaseObjectComparer.Compare(expected, new ActualDatabaseObject(expected.Identifier, expected.Definition, null, null, IsAltered: false));
        return comparisonResult.IsSuccess ? comparisonResult.Value.ExpectedHash : "unavailable";
    }
}
