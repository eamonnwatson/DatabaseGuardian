using System.Text.RegularExpressions;

namespace DatabaseGuardian.Core.Comparison.Normalizers;

/// <summary>
/// Normalizes Snowflake data type precision to default values.
/// Snowflake GET_DDL often includes explicit precision even when defaults are used,
/// causing false drift when comparing against source definitions without explicit precision.
/// </summary>
internal static class SnowflakeTypeNormalizer
{
    /// <summary>
    /// Maps Snowflake type names to their default precision specifications.
    /// Based on Snowflake documentation.
    /// </summary>
    private static readonly Dictionary<string, string> TypeDefaults = new(StringComparer.OrdinalIgnoreCase)
    {
        // Timestamp types default to 9 nanosecond precision
        ["TIMESTAMP_NTZ"] = "(9)",
        ["TIMESTAMP_LTZ"] = "(9)",
        ["TIMESTAMP_TZ"] = "(9)",
        ["TIMESTAMP"] = "(9)",
        ["DATETIME"] = "(9)",

        // Time defaults to 9 nanosecond precision
        ["TIME"] = "(9)",

        // String types
        ["VARCHAR"] = "(16777216)",
        ["STRING"] = "(16777216)",
        ["TEXT"] = "(16777216)",
        ["CHAR"] = "(1)",
        ["CHARACTER"] = "(1)",

        // Binary types
        ["BINARY"] = "(8388608)",
        ["VARBINARY"] = "(8388608)",

        // Number defaults to (38, 0)
        ["NUMBER"] = "(38,0)",
        ["DECIMAL"] = "(38,0)",
        ["NUMERIC"] = "(38,0)",
    };

    // Matches type names with optional precision: TYPE or TYPE(...) or TYPE(...)
    private static readonly Regex TypePatternRegex = new(@"\b(TIMESTAMP_NTZ|TIMESTAMP_LTZ|TIMESTAMP_TZ|TIMESTAMP|DATETIME|TIME|VARCHAR|STRING|TEXT|CHAR|CHARACTER|BINARY|VARBINARY|NUMBER|DECIMAL|NUMERIC)\s*(?:\(([^)]+)\))?", RegexOptions.IgnoreCase);

    /// <summary>
    /// Normalizes data types in a SQL definition to use Snowflake's default precision.
    /// Example: TIMESTAMP_NTZ or TIMESTAMP_NTZ(9) both normalize to TIMESTAMP_NTZ(9)
    /// Example: VARCHAR or VARCHAR(16777216) both normalize to VARCHAR(16777216)
    /// </summary>
    /// <param name="definition">The SQL definition containing type references.</param>
    /// <returns>Definition with normalized type precision.</returns>
    public static string NormalizeTypes(string definition)
    {
        ArgumentNullException.ThrowIfNull(definition);

        return TypePatternRegex.Replace(definition, match =>
        {
            var typeName = match.Groups[1].Value.ToUpperInvariant();
            var explicitPrecision = match.Groups[2].Success ? match.Groups[2].Value : null;

            // Get the default precision for this type
            if (!TypeDefaults.TryGetValue(typeName, out var defaultPrecision))
                return match.Value; // Unknown type, leave as-is

            // If explicit precision matches default, or no precision specified, normalize to default
            if (string.IsNullOrWhiteSpace(explicitPrecision))
                return $"{typeName}{defaultPrecision}";

            // Check if the explicit precision matches the default (with whitespace normalization)
            var normalizedExplicit = NormalizePrecisionFormat(explicitPrecision);
            var normalizedDefault = NormalizePrecisionFormat(defaultPrecision.Trim('(', ')'));

            if (string.Equals(normalizedExplicit, normalizedDefault, StringComparison.OrdinalIgnoreCase))
                return $"{typeName}{defaultPrecision}";

            // Non-default precision - keep as-is
            return match.Value;
        });
    }

    /// <summary>
    /// Normalizes precision format by removing whitespace around commas.
    /// Example: "38, 0" or "38 ,0" becomes "38,0"
    /// </summary>
    private static string NormalizePrecisionFormat(string precision)
    {
        return precision.Replace(" ", string.Empty, StringComparison.Ordinal);
    }

    /// <summary>
    /// Determines if a type specification uses Snowflake's default precision.
    /// </summary>
    /// <param name="typeSpec">Type specification (e.g., "VARCHAR(16777216)" or "TIMESTAMP_NTZ(9)").</param>
    /// <returns>True if the type uses default precision or has no precision specified.</returns>
    public static bool IsDefaultPrecision(string typeSpec)
    {
        ArgumentNullException.ThrowIfNull(typeSpec);

        var match = TypePatternRegex.Match(typeSpec);
        if (!match.Success)
            return false;

        var typeName = match.Groups[1].Value.ToUpperInvariant();
        var explicitPrecision = match.Groups[2].Success ? match.Groups[2].Value : null;

        if (!TypeDefaults.TryGetValue(typeName, out var defaultPrecision))
            return false;

        // No precision specified = default
        if (string.IsNullOrWhiteSpace(explicitPrecision))
            return true;

        // Compare explicit to default
        var normalizedExplicit = NormalizePrecisionFormat(explicitPrecision);
        var normalizedDefault = NormalizePrecisionFormat(defaultPrecision.Trim('(', ')'));

        return string.Equals(normalizedExplicit, normalizedDefault, StringComparison.OrdinalIgnoreCase);
    }
}
