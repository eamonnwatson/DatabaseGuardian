using SnowflakeGuardian.Core.Interfaces;
using System.Text;

namespace SnowflakeGuardian.Core.Comparison;

internal sealed class TextDefinitionDiffer : IDefinitionDiffer
{
    public string CreateDiff(string expectedDefinition, string actualDefinition)
    {
        ArgumentNullException.ThrowIfNull(expectedDefinition);
        ArgumentNullException.ThrowIfNull(actualDefinition);

        var expectedLines = SplitLines(expectedDefinition);
        var actualLines = SplitLines(actualDefinition);

        var builder = new StringBuilder();
        builder.AppendLine("--- expected");
        builder.AppendLine("+++ actual");

        var maxLineCount = Math.Max(expectedLines.Length, actualLines.Length);
        var hasDifferences = false;

        for (var index = 0; index < maxLineCount; index++)
        {
            var expectedLine = index < expectedLines.Length ? expectedLines[index] : null;
            var actualLine = index < actualLines.Length ? actualLines[index] : null;

            if (string.Equals(expectedLine, actualLine, StringComparison.Ordinal))
                continue;

            hasDifferences = true;
            builder.AppendLine($"@@ line {index + 1} @@");
            builder.AppendLine($"- {expectedLine ?? "<missing>"}");
            builder.AppendLine($"+ {actualLine ?? "<missing>"}");
        }

        if (!hasDifferences)
            builder.AppendLine("(no differences)");

        return builder.ToString();
    }

    private static string[] SplitLines(string definition)
    {
        var newlineNormalized = definition
            .Replace("\r\n", "\n", StringComparison.Ordinal)
            .Replace("\r", "\n", StringComparison.Ordinal);

        var lines = newlineNormalized.Split('\n');
        if (lines.Length is 0)
            return lines;

        return lines[^1].Length is 0
            ? lines[..^1]
            : lines;
    }
}
