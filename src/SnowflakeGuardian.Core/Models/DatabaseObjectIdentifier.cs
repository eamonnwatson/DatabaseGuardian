using SnowflakeGuardian.Core.Enums;

namespace SnowflakeGuardian.Core.Models;

public sealed record class DatabaseObjectIdentifier(DatabaseObjectType Type, string Database, string Schema, string Name, string? Signature)
{
    public DatabaseObjectType Type { get; } = Type;

    public string Database { get; } = ValidateRequired(Database, nameof(Database));

    public string Schema { get; } = ValidateRequired(Schema, nameof(Schema));

    public string Name { get; } = ValidateRequired(Name, nameof(Name));

    public string? Signature { get; } = string.IsNullOrWhiteSpace(Signature) ? null : Signature.Trim();

    public string FullyQualifiedName => $"{Database}.{Schema}.{Name}{FormatSignature(Signature)}";

    public override string ToString() => FullyQualifiedName;

    private static string ValidateRequired(string value, string parameterName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value, parameterName);
        return value.Trim();
    }

    private static string FormatSignature(string? signature)
    {
        if (string.IsNullOrWhiteSpace(signature))
            return string.Empty;

        var trimmedSignature = signature.Trim();
        return trimmedSignature.StartsWith('(') ? trimmedSignature : $"({trimmedSignature})";
    }
}
