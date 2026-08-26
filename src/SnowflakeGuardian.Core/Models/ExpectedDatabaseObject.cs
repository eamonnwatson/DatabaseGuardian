namespace SnowflakeGuardian.Core.Models;

public sealed record class ExpectedDatabaseObject(
    DatabaseObjectIdentifier Identifier,
    string Definition,
    string SourcePath,
    string? SourceRevision) : DatabaseObject(Identifier, Definition)
{
    public string SourcePath { get; } = ValidateSourcePath(SourcePath);

    public string? SourceRevision { get; } = string.IsNullOrWhiteSpace(SourceRevision) ? null : SourceRevision.Trim();

    private static string ValidateSourcePath(string sourcePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourcePath);
        return sourcePath.Trim();
    }
}
