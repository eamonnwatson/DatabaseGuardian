using SnowflakeGuardian.Core.Enums;

namespace SnowflakeGuardian.Core.Models;

public sealed record class ComparisonResult(
    DatabaseObjectIdentifier Identifier,
    ComparisonStatus Status,
    string ExpectedHash,
    string? ActualHash,
    string? Diff,
    string? ErrorMessage)
{
    public DatabaseObjectIdentifier Identifier { get; } = Identifier ?? throw new ArgumentNullException(nameof(Identifier));

    public ComparisonStatus Status { get; } = Status;

    public string ExpectedHash { get; } = ValidateExpectedHash(ExpectedHash);

    public string? ActualHash { get; } = ActualHash;

    public string? Diff { get; } = Diff;

    public string? ErrorMessage { get; } = ErrorMessage;

    private static string ValidateExpectedHash(string expectedHash)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(expectedHash);
        return expectedHash;
    }
}
