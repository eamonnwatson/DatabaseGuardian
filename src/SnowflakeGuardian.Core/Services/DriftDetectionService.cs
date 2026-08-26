using FluentResults;
using SnowflakeGuardian.Core.Enums;
using SnowflakeGuardian.Core.Interfaces;
using SnowflakeGuardian.Core.Models;

namespace SnowflakeGuardian.Core.Services;

internal sealed class DriftDetectionService(
    IExpectedObjectProvider expectedObjectProvider,
    IActualObjectProvider actualObjectProvider,
    IDatabaseObjectComparer comparer) : IDriftDetectionService
{
    private readonly IExpectedObjectProvider expectedProvider = expectedObjectProvider ?? throw new ArgumentNullException(nameof(expectedObjectProvider));
    private readonly IActualObjectProvider actualProvider = actualObjectProvider ?? throw new ArgumentNullException(nameof(actualObjectProvider));
    private readonly IDatabaseObjectComparer databaseObjectComparer = comparer ?? throw new ArgumentNullException(nameof(comparer));

    public async Task<Result<IReadOnlyCollection<ComparisonResult>>> CheckAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var expectedObjects = await expectedProvider.GetObjectsAsync(cancellationToken).ConfigureAwait(false);
            var results = new List<ComparisonResult>(expectedObjects.Count);

            foreach (var expected in expectedObjects)
            {
                cancellationToken.ThrowIfCancellationRequested();

                try
                {
                    var actual = await actualProvider.GetObjectAsync(expected.Identifier, cancellationToken).ConfigureAwait(false);
                    var comparisonResult = databaseObjectComparer.Compare(expected, actual);

                    if (comparisonResult.IsSuccess)
                    {
                        results.Add(comparisonResult.Value);
                        continue;
                    }

                    var expectedHash = ComputeExpectedHash(expected);
                    var errorMessage = string.Join("; ", comparisonResult.Errors.Select(error => error.Message));
                    results.Add(new ComparisonResult(expected.Identifier, ComparisonStatus.Error, expectedHash, null, null, errorMessage));
                }
                catch (Exception exception)
                {
                    var expectedHash = ComputeExpectedHash(expected);
                    results.Add(new ComparisonResult(expected.Identifier, ComparisonStatus.Error, expectedHash, null, null, exception.Message));
                }
            }

            return Result.Ok<IReadOnlyCollection<ComparisonResult>>(results);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception)
        {
            return Result.Fail<IReadOnlyCollection<ComparisonResult>>(exception.Message);
        }
    }

    private string ComputeExpectedHash(ExpectedDatabaseObject expected)
    {
        var comparisonResult = databaseObjectComparer.Compare(expected, new ActualDatabaseObject(expected.Identifier, expected.Definition, null));
        return comparisonResult.IsSuccess ? comparisonResult.Value.ExpectedHash : "unavailable";
    }
}
