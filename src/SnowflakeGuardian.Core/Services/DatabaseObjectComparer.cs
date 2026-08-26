using FluentResults;
using SnowflakeGuardian.Core.Enums;
using SnowflakeGuardian.Core.Interfaces;
using SnowflakeGuardian.Core.Models;

namespace SnowflakeGuardian.Core.Services;

internal sealed class DatabaseObjectComparer(
    IDefinitionNormalizer normalizer,
    IDefinitionHasher hasher,
    IDefinitionDiffer differ) : IDatabaseObjectComparer
{
    private readonly IDefinitionNormalizer definitionNormalizer = normalizer ?? throw new ArgumentNullException(nameof(normalizer));
    private readonly IDefinitionHasher definitionHasher = hasher ?? throw new ArgumentNullException(nameof(hasher));
    private readonly IDefinitionDiffer definitionDiffer = differ ?? throw new ArgumentNullException(nameof(differ));

    public Result<ComparisonResult> Compare(ExpectedDatabaseObject expected, ActualDatabaseObject? actual)
    {
        if (expected is null)
            return Result.Fail<ComparisonResult>("Expected database object cannot be null.");

        try
        {
            var normalizedExpectedDefinition = definitionNormalizer.Normalize(expected.Identifier.Type, expected.Definition);
            var expectedHash = definitionHasher.ComputeHash(normalizedExpectedDefinition);

            if (actual is null)
                return Result.Ok(new ComparisonResult(expected.Identifier, ComparisonStatus.Missing, expectedHash, null, null, null));

            var normalizedActualDefinition = definitionNormalizer.Normalize(expected.Identifier.Type, actual.Definition);
            var actualHash = definitionHasher.ComputeHash(normalizedActualDefinition);

            if (string.Equals(expectedHash, actualHash, StringComparison.Ordinal))
                return Result.Ok(new ComparisonResult(expected.Identifier, ComparisonStatus.Match, expectedHash, actualHash, null, null));

            var diff = definitionDiffer.CreateDiff(normalizedExpectedDefinition, normalizedActualDefinition);
            return Result.Ok(new ComparisonResult(expected.Identifier, ComparisonStatus.Modified, expectedHash, actualHash, diff, null));
        }
        catch (Exception exception)
        {
            return Result.Fail<ComparisonResult>(exception.Message);
        }
    }
}
