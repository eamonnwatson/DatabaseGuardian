namespace SnowflakeGuardian.Core.Models;

public record class DatabaseObject(DatabaseObjectIdentifier Identifier, string? Definition)
{
    public DatabaseObjectIdentifier Identifier { get; } = Identifier ?? throw new ArgumentNullException(nameof(Identifier));
}