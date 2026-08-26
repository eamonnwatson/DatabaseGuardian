namespace SnowflakeGuardian.Core.Models;

public sealed record class ActualDatabaseObject(
    DatabaseObjectIdentifier Identifier,
    string Definition,
    DateTimeOffset? LastAltered) : DatabaseObject(Identifier, Definition)
{
    public DateTimeOffset? LastAltered { get; } = LastAltered;
}
