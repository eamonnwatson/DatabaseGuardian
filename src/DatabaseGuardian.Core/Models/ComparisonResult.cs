using DatabaseGuardian.Core.Enums;

namespace DatabaseGuardian.Core.Models;

public sealed record class ComparisonResult(DatabaseObjectIdentifier Identifier, ComparisonStatus Status, string ExpectedHash, string? ActualHash, string? ExpectedDefinition, string? ActualDefinition, string? Diff, DefinitionDiff? DiffModel, string? ErrorMessage, DateTimeOffset? LastAltered, string? LastAlteredBy)
{
    public DatabaseObjectIdentifier Identifier { get; } = Identifier ?? throw new ArgumentNullException(nameof(Identifier));

    public string ExpectedHash { get; } = ValidateExpectedHash(ExpectedHash);

    private static string ValidateExpectedHash(string expectedHash)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(expectedHash);
        return expectedHash;
    }
}
