namespace SnowflakeGuardian.Core.Models;

public record class DatabaseObject(DatabaseObjectIdentifier Identifier, string Definition)
{
    public DatabaseObjectIdentifier Identifier { get; } = Identifier ?? throw new ArgumentNullException(nameof(Identifier));

    public string Definition { get; } = ValidateDefinition(Definition);

    private static string ValidateDefinition(string definition)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(definition);
        return definition;
    }
}
