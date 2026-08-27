using System.Text;
using System.Text.RegularExpressions;

namespace DatabaseGuardian.Core.Comparison.Normalizers;

/// <summary>
/// Extracts and unescapes procedure/function bodies from Snowflake's GET_DDL format.
/// Snowflake serializes procedure/function bodies as: AS 'DECLARE ... END'
/// with escaped single quotes ('') that need to be unescaped (').
/// </summary>
internal static class ProcedureFunctionBodyExtractor
{
    // Matches the AS '...' wrapper in Snowflake GET_DDL output for procedures/functions
    // Captures content between AS ' and final '
    private static readonly Regex AsWrapperRegex = new(@"(?i)\bAS\s+'(.*)'", RegexOptions.Singleline);

    /// <summary>
    /// Detects if a definition contains a Snowflake procedure/function body wrapper (AS '...').
    /// </summary>
    /// <param name="definition">The SQL definition to check.</param>
    /// <returns>True if the definition appears to have an AS '...' wrapper.</returns>
    public static bool HasBodyWrapper(string definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        return AsWrapperRegex.IsMatch(definition);
    }

    /// <summary>
    /// Extracts and unescapes a procedure/function body from Snowflake's AS '...' wrapper format.
    /// If no wrapper is detected, returns the original definition.
    /// </summary>
    /// <param name="definition">The Snowflake GET_DDL output definition.</param>
    /// <returns>The extracted and unescaped body, or original definition if no wrapper found.</returns>
    public static string ExtractAndUnescapeBody(string definition)
    {
        ArgumentNullException.ThrowIfNull(definition);

        var match = AsWrapperRegex.Match(definition);
        if (!match.Success)
            return definition;

        // Extract the body content (everything between AS ' and final ')
        var escapedBody = match.Groups[1].Value;

        // Unescape doubled single quotes: '' -> '
        var unescapedBody = UnescapeQuotes(escapedBody);

        // Reconstruct the definition with the unescaped body
        // Keep the signature/parameters before AS, replace the wrapper with unescaped body
        var beforeAs = definition[..match.Groups[0].Index];
        return $"{beforeAs}AS\n{unescapedBody}";
    }

    /// <summary>
    /// Unescapes doubled single quotes in a string literal.
    /// Snowflake escapes single quotes as '' within the AS '...' wrapper.
    /// This method converts '' back to '.
    /// </summary>
    /// <param name="escaped">The escaped string.</param>
    /// <returns>The unescaped string.</returns>
    private static string UnescapeQuotes(string escaped)
    {
        if (string.IsNullOrEmpty(escaped))
            return escaped;

        // Use StringBuilder for efficient string building
        var result = new StringBuilder(escaped.Length);
        var inQuote = false;
        var previousWasQuote = false;

        foreach (var ch in escaped)
        {
            if (ch == '\'')
            {
                if (previousWasQuote)
                {
                    // Second quote in a row - this is an escaped quote, output one '
                    result.Append('\'');
                    previousWasQuote = false;
                }
                else
                {
                    // First quote - mark and continue
                    previousWasQuote = true;
                    inQuote = !inQuote;
                }
            }
            else
            {
                if (previousWasQuote)
                {
                    // Previous was a single quote (not escaped) - add it now
                    result.Append('\'');
                    previousWasQuote = false;
                }
                result.Append(ch);
            }
        }

        // Handle trailing quote
        if (previousWasQuote)
            result.Append('\'');

        return result.ToString();
    }

    /// <summary>
    /// Determines if a definition should have its body extracted based on content analysis.
    /// Checks if the definition contains typical Snowflake procedure/function body markers.
    /// </summary>
    /// <param name="definition">The SQL definition to analyze.</param>
    /// <returns>True if body extraction should be attempted.</returns>
    public static bool ShouldExtractBody(string definition)
    {
        ArgumentNullException.ThrowIfNull(definition);

        // Check for common procedure/function body indicators
        var upperDef = definition.ToUpperInvariant();
        return upperDef.Contains("AS '") &&
               (upperDef.Contains("DECLARE") ||
                upperDef.Contains("BEGIN") ||
                upperDef.Contains("RETURN") ||
                upperDef.Contains("$$"));
    }
}
