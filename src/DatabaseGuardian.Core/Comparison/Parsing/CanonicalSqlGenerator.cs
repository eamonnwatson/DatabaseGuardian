using Microsoft.Extensions.Logging;

namespace DatabaseGuardian.Core.Comparison.Parsing;

/// <summary>
/// Generates canonical SQL strings from normalized SQL components.
/// Ensures consistent, deterministic output for comparison purposes.
/// </summary>
internal sealed class CanonicalSqlGenerator
{
    private readonly ILogger? _logger;

    public CanonicalSqlGenerator(ILogger? logger = null)
    {
        _logger = logger;
    }

    /// <summary>
    /// Generates a canonical SQL string from parsed and normalized components.
    /// </summary>
    /// <param name="components">The normalized SQL components.</param>
    /// <returns>Canonical SQL string suitable for hashing and comparison.</returns>
    public string Generate(SqlComponents components)
    {
        ArgumentNullException.ThrowIfNull(components);

        if (!components.IsValid)
        {
            _logger?.LogWarning("Generating canonical SQL from invalid components, returning original");
            return components.OriginalSql;
        }

        // The normalized SQL from SqlAstNormalizer is already in canonical form
        // This method serves as a final validation and potential future extension point
        var canonical = components.NormalizedSql;

        // Ensure consistency
        canonical = EnsureConsistentFormat(canonical);

        return canonical;
    }

    /// <summary>
    /// Ensures the canonical SQL has consistent final formatting.
    /// </summary>
    /// <param name="sql">The normalized SQL.</param>
    /// <returns>SQL with consistent formatting applied.</returns>
    private static string EnsureConsistentFormat(string sql)
    {
        if (string.IsNullOrWhiteSpace(sql))
            return string.Empty;

        // Trim any leading/trailing whitespace
        var trimmed = sql.Trim();

        // Ensure trailing newline for consistency
        if (!trimmed.EndsWith('\n'))
            trimmed += '\n';

        return trimmed;
    }

    /// <summary>
    /// Validates that canonical SQL is suitable for comparison.
    /// </summary>
    /// <param name="canonical">The canonical SQL to validate.</param>
    /// <returns>True if the canonical SQL is valid for comparison.</returns>
    public static bool IsValidCanonical(string canonical)
    {
        if (string.IsNullOrWhiteSpace(canonical))
            return false;

        // Basic validation - canonical SQL should have content
        var trimmed = canonical.Trim();
        return trimmed.Length > 0;
    }

    /// <summary>
    /// Compares two canonical SQL strings for equivalence.
    /// This is a simple ordinal comparison since both should already be normalized.
    /// </summary>
    /// <param name="canonical1">First canonical SQL.</param>
    /// <param name="canonical2">Second canonical SQL.</param>
    /// <returns>True if the canonical forms are equivalent.</returns>
    public static bool AreEquivalent(string canonical1, string canonical2)
    {
        ArgumentNullException.ThrowIfNull(canonical1);
        ArgumentNullException.ThrowIfNull(canonical2);

        // Direct ordinal comparison - normalization should make equivalent SQL identical
        return string.Equals(canonical1, canonical2, StringComparison.Ordinal);
    }
}
