using System.Text.RegularExpressions;

namespace DatabaseGuardian.Core.Comparison.Normalizers;

/// <summary>
/// Normalizes identifier quoting in Snowflake SQL definitions.
/// Snowflake GET_DDL often adds quotes around identifiers even when not required,
/// causing false drift when comparing to source definitions without quotes.
/// 
/// Removes quotes when:
/// - Identifier is uppercase
/// - Contains only alphanumeric and underscore
/// - Doesn't start with a digit
/// - Not a Snowflake reserved word
/// 
/// Preserves quotes when:
/// - Contains lowercase letters
/// - Contains spaces or special characters
/// - Is a reserved word
/// </summary>
internal static class IdentifierQuoteNormalizer
{
    /// <summary>
    /// Common Snowflake reserved words that must remain quoted if used as identifiers.
    /// This is a subset of commonly encountered reserved words.
    /// </summary>
    private static readonly HashSet<string> ReservedWords = new(StringComparer.OrdinalIgnoreCase)
    {
        "SELECT", "FROM", "WHERE", "INSERT", "UPDATE", "DELETE", "CREATE", "DROP", "ALTER",
        "TABLE", "VIEW", "INDEX", "AS", "ON", "JOIN", "LEFT", "RIGHT", "INNER", "OUTER",
        "ORDER", "GROUP", "BY", "HAVING", "UNION", "ALL", "DISTINCT", "AND", "OR", "NOT",
        "NULL", "IS", "IN", "BETWEEN", "LIKE", "EXISTS", "CASE", "WHEN", "THEN", "ELSE", "END",
        "PRIMARY", "KEY", "FOREIGN", "REFERENCES", "UNIQUE", "DEFAULT", "CHECK", "CONSTRAINT",
        "PROCEDURE", "FUNCTION", "RETURNS", "RETURN", "DECLARE", "BEGIN", "IF", "WHILE", "FOR",
        "LOOP", "EXECUTE", "SET", "GRANT", "REVOKE", "COMMIT", "ROLLBACK", "SAVEPOINT",
        "SEQUENCE", "STAGE", "PIPE", "STREAM", "TASK", "WAREHOUSE", "DATABASE", "SCHEMA",
        "USER", "ROLE", "GRANT", "TO", "WITH", "WITHOUT", "COMMENT", "CLUSTER", "PARTITION",
        "VALUES", "INTO", "LIMIT", "OFFSET", "FETCH", "ROWS", "ONLY", "FIRST", "NEXT",
        "CAST", "CONVERT", "TRY_CAST", "IFF", "QUALIFY", "OVER", "PARTITION", "RANGE",
        "CURRENT_DATE", "CURRENT_TIME", "CURRENT_TIMESTAMP", "CURRENT_USER", "SESSION_USER",
        "SYSTEM", "ACCOUNT", "ORGANIZATION"
    };

    // Matches quoted identifiers: "identifier" but not string literals 'value'
    private static readonly Regex QuotedIdentifierRegex = new(@"""([^""]+)""", RegexOptions.None);

    // Validates identifier without quotes: alphanumeric, underscore, doesn't start with digit
    private static readonly Regex ValidUnquotedIdentifierRegex = new(@"^[A-Z_][A-Z0-9_]*$", RegexOptions.None);

    /// <summary>
    /// Normalizes identifier quoting in a SQL definition by removing unnecessary quotes.
    /// </summary>
    /// <param name="definition">The SQL definition with quoted identifiers.</param>
    /// <returns>Definition with unnecessary quotes removed.</returns>
    public static string NormalizeQuotes(string definition)
    {
        ArgumentNullException.ThrowIfNull(definition);

        return QuotedIdentifierRegex.Replace(definition, match =>
        {
            var quotedIdentifier = match.Value; // Includes quotes: "NAME"
            var identifier = match.Groups[1].Value; // Without quotes: NAME

            // Determine if quotes are necessary
            if (QuotesAreNecessary(identifier))
                return quotedIdentifier; // Keep quotes

            // Quotes are unnecessary - return unquoted identifier
            return identifier;
        });
    }

    /// <summary>
    /// Determines if an identifier requires quotes.
    /// </summary>
    /// <param name="identifier">The identifier without quotes.</param>
    /// <returns>True if quotes must be preserved.</returns>
    private static bool QuotesAreNecessary(string identifier)
    {
        if (string.IsNullOrWhiteSpace(identifier))
            return true;

        // Check if it's a reserved word
        if (ReservedWords.Contains(identifier))
            return true;

        // Check if it contains lowercase letters (Snowflake identifiers are case-insensitive when unquoted)
        if (identifier.Any(char.IsLower))
            return true;

        // Check if it contains spaces or special characters (other than underscore)
        if (identifier.Any(ch => !char.IsLetterOrDigit(ch) && ch != '_'))
            return true;

        // Check if it starts with a digit
        if (char.IsDigit(identifier[0]))
            return true;

        // Check if it's a valid unquoted identifier (uppercase alphanumeric + underscore)
        if (!ValidUnquotedIdentifierRegex.IsMatch(identifier))
            return true;

        // Quotes are not necessary
        return false;
    }

    /// <summary>
    /// Determines if an identifier should be quoted based on Snowflake rules.
    /// </summary>
    /// <param name="identifier">The identifier to check.</param>
    /// <returns>True if the identifier requires quotes.</returns>
    public static bool ShouldBeQuoted(string identifier)
    {
        ArgumentNullException.ThrowIfNull(identifier);
        return QuotesAreNecessary(identifier);
    }

    /// <summary>
    /// Adds quotes to an identifier if necessary.
    /// </summary>
    /// <param name="identifier">The identifier without quotes.</param>
    /// <returns>Quoted identifier if necessary, otherwise unquoted.</returns>
    public static string QuoteIfNecessary(string identifier)
    {
        ArgumentNullException.ThrowIfNull(identifier);
        return QuotesAreNecessary(identifier) ? $"\"{identifier}\"" : identifier;
    }
}
