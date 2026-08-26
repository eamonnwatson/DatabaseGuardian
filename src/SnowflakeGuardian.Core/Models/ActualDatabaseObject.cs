namespace SnowflakeGuardian.Core.Models;

public sealed record class ActualDatabaseObject(DatabaseObjectIdentifier Identifier, string Definition, DateTimeOffset? LastAltered, string? LastAlteredBy, bool IsAltered) : DatabaseObject(Identifier, Definition);
