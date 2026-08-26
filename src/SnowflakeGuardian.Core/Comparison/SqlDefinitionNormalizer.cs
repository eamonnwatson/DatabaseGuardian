using SnowflakeGuardian.Core.Enums;
using SnowflakeGuardian.Core.Interfaces;

namespace SnowflakeGuardian.Core.Comparison;

internal sealed class SqlDefinitionNormalizer : IDefinitionNormalizer
{
    public string Normalize(DatabaseObjectType type, string definition)
    {
        ArgumentNullException.ThrowIfNull(definition);

        return type switch
        {
            _ => NormalizeSqlLikeDefinition(definition),
        };
    }

    private static string NormalizeSqlLikeDefinition(string definition)
    {
        var newlineNormalized = definition
            .Replace("\r\n", "\n", StringComparison.Ordinal)
            .Replace("\r", "\n", StringComparison.Ordinal);

        var trimmed = newlineNormalized.Trim();
        if (trimmed.Length is 0)
            return string.Empty;

        var lines = trimmed.Split('\n');
        var normalizedLines = new List<string>(lines.Length);

        var previousLineWasBlank = false;

        foreach (var line in lines)
        {
            var trailingWhitespaceTrimmed = line.TrimEnd();
            var currentLineIsBlank = trailingWhitespaceTrimmed.Length is 0;

            if (currentLineIsBlank)
            {
                if (previousLineWasBlank)
                    continue;

                normalizedLines.Add(string.Empty);
                previousLineWasBlank = true;
                continue;
            }

            normalizedLines.Add(trailingWhitespaceTrimmed);
            previousLineWasBlank = false;
        }

        var normalized = string.Join('\n', normalizedLines);
        return $"{normalized}\n";
    }
}
