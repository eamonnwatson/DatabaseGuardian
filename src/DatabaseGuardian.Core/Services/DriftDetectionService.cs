using DatabaseGuardian.Core.Enums;
using DatabaseGuardian.Core.Interfaces;
using DatabaseGuardian.Core.Models;
using DatabaseGuardian.Core.Options;
using FluentResults;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace DatabaseGuardian.Core.Services;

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

        var expectedResult = await expectedProvider.GetObjectsAsync(cancellationToken).ConfigureAwait(false);

        if (expectedResult.IsFailed)
            return Result.Fail(expectedResult.Errors);

        var expectedObjects = expectedResult.Value;

        var actualBatchResult = await actualProvider
            .GetObjectsAsync(expectedObjects.Select(expected => expected.Identifier).ToArray(), sinceDate, includeAllDefinitions, cancellationToken)
            .ConfigureAwait(false);

        if (actualBatchResult.IsFailed)
        {
            logger.LogError("Failed to fetch actual Snowflake objects: {Errors}", string.Join("; ", actualBatchResult.Errors.Select(error => error.Message)));
            return Result.Fail(actualBatchResult.Errors);
        }

        var actualObjectsByIdentifier = actualBatchResult.Value.ToDictionary(actual => actual.Identifier);
        var results = new List<ComparisonResult>(expectedObjects.Count);

        foreach (var expected in expectedObjects)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ActualDatabaseObject? actualObject = null;

            try
            {
                actualObjectsByIdentifier.TryGetValue(expected.Identifier, out actualObject);

                if (!includeAllDefinitions && actualObject is not null && !actualObject.IsAltered)
                {
                    var skippedExpectedHash = ComputeExpectedHash(expected);
                    results.Add(new ComparisonResult(expected.Identifier, ComparisonStatus.NotChecked, skippedExpectedHash, null, expected.Definition, actualObject.Definition, null, null, null, actualObject.LastAltered, actualObject.LastAlteredBy));
                    continue;
                }

                var comparisonResult = databaseObjectComparer.Compare(expected, actualObject);

                if (comparisonResult.IsSuccess)
                {
                    results.Add(comparisonResult.Value);
                    continue;
                }

                var expectedHash = ComputeExpectedHash(expected);
                var errorMessage = string.Join("; ", comparisonResult.Errors.Select(error => error.Message));
                results.Add(new ComparisonResult(expected.Identifier, ComparisonStatus.Error, expectedHash, null, expected.Definition, actualObject?.Definition, null, null, errorMessage, null, null));
            }
            catch (Exception exception)
            {
                var expectedHash = ComputeExpectedHash(expected);
                results.Add(new ComparisonResult(expected.Identifier, ComparisonStatus.Error, expectedHash, null, expected.Definition, actualObject?.Definition, null, null, exception.Message, null, null));
            }
        }

        return results;
    }

    private string ComputeExpectedHash(ExpectedDatabaseObject expected)
    {
        if (expected.Definition is null)
            return "unavailable";

        var comparisonResult = databaseObjectComparer.Compare(expected, new ActualDatabaseObject(expected.Identifier, expected.Definition, null, null, IsAltered: false));
        return comparisonResult.IsSuccess ? comparisonResult.Value.ExpectedHash : "unavailable";
    }
}
