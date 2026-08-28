using DatabaseGuardian.Core.Enums;
using DatabaseGuardian.Core.Interfaces;
using DatabaseGuardian.Core.Models;
using FluentResults;

namespace DatabaseGuardian.Core.Services;

internal sealed class DatabaseObjectComparer(IDefinitionNormalizer normalizer, IDefinitionHasher hasher, IDefinitionDiffer differ) : IDatabaseObjectComparer
{
    private readonly IDefinitionNormalizer definitionNormalizer = normalizer ?? throw new ArgumentNullException(nameof(normalizer));
    private readonly IDefinitionHasher definitionHasher = hasher ?? throw new ArgumentNullException(nameof(hasher));
    private readonly IDefinitionDiffer definitionDiffer = differ ?? throw new ArgumentNullException(nameof(differ));

    public Result<ComparisonResult> Compare(ExpectedDatabaseObject expected, ActualDatabaseObject? actual)
    {
        if (expected is null)
            return Result.Fail("Expected database object cannot be null.");

        if (expected.Definition is null)
            return Result.Fail("Expected definition cannot be null.");

        var normalizedExpectedDefinition = definitionNormalizer.Normalize(expected.Identifier.Type, expected.Definition);
        var expectedHash = definitionHasher.ComputeHash(normalizedExpectedDefinition);

        if (actual is null)
            return new ComparisonResult(expected.Identifier, ComparisonStatus.Missing, expectedHash, null, expected.Definition, null, null, null, null, null, null);

        if (actual.Definition is null)
            return Result.Fail("Actual definition cannot be null.");

        var normalizedActualDefinition = definitionNormalizer.Normalize(expected.Identifier.Type, actual.Definition);
        var actualHash = definitionHasher.ComputeHash(normalizedActualDefinition);

        if (string.Equals(expectedHash, actualHash, StringComparison.Ordinal))
            return new ComparisonResult(expected.Identifier, ComparisonStatus.Match, expectedHash, actualHash, expected.Definition, actual.Definition, null, null, null, actual.LastAltered, actual.LastAlteredBy);

        var diffResult = definitionDiffer.CreateDiff(normalizedExpectedDefinition, normalizedActualDefinition);

        if (diffResult.IsFailed)
            return diffResult.ToResult();

        return new ComparisonResult(expected.Identifier, ComparisonStatus.Modified, expectedHash, actualHash, expected.Definition, actual.Definition, null, diffResult.Value, null, actual.LastAltered, actual.LastAlteredBy);
    }
}
