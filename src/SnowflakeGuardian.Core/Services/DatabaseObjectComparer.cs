using FluentResults;
using Microsoft.Extensions.Logging;
using SnowflakeGuardian.Core.Enums;
using SnowflakeGuardian.Core.Interfaces;
using SnowflakeGuardian.Core.Models;

namespace SnowflakeGuardian.Core.Services;

internal sealed class DatabaseObjectComparer(IDefinitionNormalizer normalizer, IDefinitionHasher hasher, IDefinitionDiffer differ, ILogger<DatabaseObjectComparer> logger) : IDatabaseObjectComparer
{
    private readonly IDefinitionNormalizer definitionNormalizer = normalizer ?? throw new ArgumentNullException(nameof(normalizer));
    private readonly IDefinitionHasher definitionHasher = hasher ?? throw new ArgumentNullException(nameof(hasher));
    private readonly IDefinitionDiffer definitionDiffer = differ ?? throw new ArgumentNullException(nameof(differ));
    private readonly ILogger<DatabaseObjectComparer> logger = logger;

    public Result<ComparisonResult> Compare(ExpectedDatabaseObject expected, ActualDatabaseObject? actual)
    {
        if (expected is null)
            return Result.Fail<ComparisonResult>("Expected database object cannot be null.");

        if (expected.Definition is null)
            return Result.Fail<ComparisonResult>("Expected definition cannot be null.");

        try
        {
            logger.LogDebug("Normalizing expected definition for {ObjectIdentifier}", expected.Identifier);
            var normalizedExpectedDefinition = definitionNormalizer.Normalize(expected.Identifier.Type, expected.Definition);
            var expectedHash = definitionHasher.ComputeHash(normalizedExpectedDefinition);

            if (actual is null)
            {
                logger.LogDebug("Actual object missing for {ObjectIdentifier}", expected.Identifier);
                return Result.Ok(new ComparisonResult(expected.Identifier, ComparisonStatus.Missing, expectedHash, null, null, null, null, null));
            }

            if (actual.Definition is null)
                return Result.Fail<ComparisonResult>("Actual definition cannot be null.");

            logger.LogDebug("Normalizing actual definition for {ObjectIdentifier}", expected.Identifier);
            var normalizedActualDefinition = definitionNormalizer.Normalize(expected.Identifier.Type, actual.Definition);
            var actualHash = definitionHasher.ComputeHash(normalizedActualDefinition);

            if (string.Equals(expectedHash, actualHash, StringComparison.Ordinal))
            {
                logger.LogDebug("Comparison status for {ObjectIdentifier}: {Status}", expected.Identifier, ComparisonStatus.Match);
                return Result.Ok(new ComparisonResult(expected.Identifier, ComparisonStatus.Match, expectedHash, actualHash, null, null, actual.LastAltered, actual.LastAlteredBy));
            }

            logger.LogDebug("Definition drift detected for {ObjectIdentifier}; generating diff", expected.Identifier);
            var diff = definitionDiffer.CreateDiff(normalizedExpectedDefinition, normalizedActualDefinition);
            return Result.Ok(new ComparisonResult(expected.Identifier, ComparisonStatus.Modified, expectedHash, actualHash, diff, null, actual.LastAltered, actual.LastAlteredBy));
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Comparison failed for {ObjectIdentifier}", expected.Identifier);
            return Result.Fail<ComparisonResult>(exception.Message);
        }
    }
}
