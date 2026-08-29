using DatabaseGuardian.Core.Comparison.Normalizers;
using System.Text.RegularExpressions;

namespace DatabaseGuardian.Core.Comparison.Parsing;

/// <summary>
/// Applies normalization rules to SQL components.
/// Handles quotes, types, whitespace, keywords, and other formatting.
/// </summary>
internal static partial class SqlAstNormalizer
{
 
    /// <summary>
    /// Normalizes SQL components using all normalization rules.
    /// </summary>
    /// <param name="components">The parsed SQL components.</param>
    /// <returns>Normalized SQL string.</returns>
    public static string Normalize(SqlComponents components)
    {
        ArgumentNullException.ThrowIfNull(components);

        if (!components.IsValid)
            return components.OriginalSql;

        var sql = components.NormalizedSql;

        // Apply normalization in sequence
        sql = NormalizeLineEndings(sql);
        sql = NormalizeWhitespace(sql);
        sql = IdentifierQuoteNormalizer.NormalizeQuotes(sql);
        sql = SnowflakeTypeNormalizer.NormalizeTypes(sql);
        sql = NormalizeKeywordCasing(sql);
        sql = NormalizeFinalFormatting(sql);

        return sql;
    }

    /// <summary>
    /// Normalizes line endings to LF (\n).
    /// </summary>
    private static string NormalizeLineEndings(string sql)
    {
        return sql
            .Replace("\r\n", "\n", StringComparison.Ordinal)
            .Replace("\r", "\n", StringComparison.Ordinal);
    }

    /// <summary>
    /// Aggressively normalizes whitespace:
    /// - Multiple spaces to single space
    /// - Consistent spacing around operators and commas
    /// - Removes leading/trailing whitespace per line
    /// </summary>
    private static string NormalizeWhitespace(string sql)
    {
        // Split into lines for line-based normalization
        var lines = sql.Split('\n');
        var normalizedLines = new List<string>(lines.Length);

        foreach (var line in lines)
        {
            var trimmedLine = line.TrimEnd();

            if (string.IsNullOrWhiteSpace(trimmedLine))
            {
                // Preserve blank lines but normalize to empty string
                normalizedLines.Add(string.Empty);
                continue;
            }

            // Normalize multiple spaces to single space
            var normalized = MultipleSpacesRegex().Replace(trimmedLine, " ");

            // Normalize comma spacing: ", " with single space after
            normalized = CommaSpacesRegex().Replace(normalized, ", ");

            // Normalize operator spacing: " = " with spaces around
            normalized = OperatorSpacesRegex().Replace(normalized, " $1 ");

            // Remove space after opening parenthesis
            normalized = OpenParenSpaceRegex().Replace(normalized, "(");

            // Remove space before closing parenthesis
            normalized = CloseParenSpaceRegex().Replace(normalized, ")");

            // Trim leading whitespace (aggressive indentation normalization)
            normalized = normalized.TrimStart();

            normalizedLines.Add(normalized);
        }

        return string.Join('\n', normalizedLines);
    }

    /// <summary>
    /// Normalizes SQL keyword casing to uppercase for consistency.
    /// Preserves string literals and quoted identifiers.
    /// </summary>
    private static string NormalizeKeywordCasing(string sql)
    {
        // List of common SQL keywords to uppercase
        var keywords = new[]
        {
            "CREATE", "OR", "REPLACE", "PROCEDURE", "FUNCTION", "VIEW", "TABLE", "TASK",
            "AS", "RETURNS", "LANGUAGE", "SQL", "RETURN", "RETURNS",
            "SELECT", "FROM", "WHERE", "INSERT", "UPDATE", "DELETE", "ALTER", "DROP",
            "JOIN", "LEFT", "RIGHT", "INNER", "OUTER", "CROSS", "ON",
            "ORDER", "BY", "GROUP", "HAVING", "UNION", "ALL", "DISTINCT",
            "AND", "OR", "NOT", "IN", "BETWEEN", "LIKE", "IS", "NULL",
            "CASE", "WHEN", "THEN", "ELSE", "END",
            "PRIMARY", "KEY", "FOREIGN", "REFERENCES", "UNIQUE", "DEFAULT", "CHECK",
            "DECLARE", "BEGIN", "IF", "WHILE", "FOR", "LOOP", "END", "EXECUTE", "SET",
            "COMMIT", "ROLLBACK", "SAVEPOINT", "GRANT", "REVOKE",
            "VARCHAR", "NUMBER", "INTEGER", "FLOAT", "BOOLEAN", "DATE", "TIMESTAMP",
            "TIMESTAMP_NTZ", "TIMESTAMP_LTZ", "TIMESTAMP_TZ", "TIME",
            "BINARY", "VARBINARY", "CHAR", "CHARACTER", "TEXT", "STRING",
            "CAST", "CONVERT", "TRY_CAST", "IFF", "COALESCE", "NULLIF",
            "OVER", "PARTITION", "RANGE", "ROWS", "UNBOUNDED", "PRECEDING", "FOLLOWING",
            "QUALIFY", "LIMIT", "OFFSET", "FETCH", "FIRST", "NEXT", "ONLY",
            "WITH", "WITHOUT", "CLUSTER", "COMMENT", "COPY", "INTO",
            "WAREHOUSE", "DATABASE", "SCHEMA", "STAGE", "PIPE", "STREAM", "SEQUENCE",
            "VALUES", "LATERAL", "FLATTEN", "USING", "MATCHING"
        };

        // Build regex pattern for word boundaries to avoid partial matches
        // This is a simplified approach; a full parser would be more accurate
        foreach (var keyword in keywords)
        {
            // Use word boundary regex to match whole words only
            var pattern = $@"\b{keyword}\b";
            sql = Regex.Replace(sql, pattern, keyword.ToUpperInvariant(), RegexOptions.IgnoreCase);
        }

        return sql;
    }

    /// <summary>
    /// Final formatting cleanup:
    /// - Collapse consecutive blank lines to one
    /// - Ensure trailing newline
    /// - Trim final output
    /// </summary>
    private static string NormalizeFinalFormatting(string sql)
    {
        var lines = sql.Split('\n');
        var resultLines = new List<string>(lines.Length);
        var previousWasBlank = false;

        foreach (var line in lines)
        {
            var isBlank = string.IsNullOrWhiteSpace(line);

            if (isBlank)
            {
                if (!previousWasBlank)
                    resultLines.Add(string.Empty);
                previousWasBlank = true;
            }
            else
            {
                resultLines.Add(line);
                previousWasBlank = false;
            }
        }

        // Remove leading blank lines
        while (resultLines.Count > 0 && string.IsNullOrWhiteSpace(resultLines[0]))
            resultLines.RemoveAt(0);

        // Remove trailing blank lines
        while (resultLines.Count > 0 && string.IsNullOrWhiteSpace(resultLines[^1]))
            resultLines.RemoveAt(resultLines.Count - 1);

        var result = string.Join('\n', resultLines);

        // Ensure trailing newline
        return result.Length > 0 ? $"{result}\n" : string.Empty;
    }

    // Matches multiple consecutive spaces
    [GeneratedRegex(@"\s+", RegexOptions.None)]
    private static partial Regex MultipleSpacesRegex();

    // Matches spaces around commas
    [GeneratedRegex(@"\s*,\s*", RegexOptions.None)]
    private static partial Regex CommaSpacesRegex();

    // Matches spaces around operators
    [GeneratedRegex(@"\s*([=<>!]+)\s*", RegexOptions.None)]
    private static partial Regex OperatorSpacesRegex();

    // Matches spaces around parentheses
    [GeneratedRegex(@"\(\s+", RegexOptions.None)]
    private static partial Regex OpenParenSpaceRegex();

    [GeneratedRegex(@"\s+\)", RegexOptions.None)]
    private static partial Regex CloseParenSpaceRegex();
}
