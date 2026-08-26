namespace SnowflakeGuardian.Core.Models;

public sealed record class GuardianOptions
{
    public static GuardianOptions Default { get; } = new();

    public bool IncludeDiffForModifiedObjects { get; init; } = true;
}
