using FluentResults;

namespace DatabaseGuardian.Core.Comparison.Parsing;

/// <summary>
/// Lightweight SQL parser for Snowflake SQL normalization.
/// Focuses on extracting and normalizing key SQL components rather than full semantic parsing.
/// Provides fallback to basic text normalization if parsing encounters issues.
/// </summary>
internal static class SnowflakeSqlParser
{
    /// <summary>
    /// Attempts to parse Snowflake SQL into a structured format for normalization.
    /// </summary>
    /// <param name="sql">The SQL definition to parse.</param>
    /// <returns>A result containing parsed components or one or more parse errors.</returns>
    public static Result<SqlComponents> Parse(string sql)
    {
        ArgumentNullException.ThrowIfNull(sql);

        try
        {
            // For now, we'll use a lightweight approach focused on normalization needs
            // Rather than full AST parsing, we'll extract key components

            var components = new SqlComponents
            {
                OriginalSql = sql,
                IsValid = true
            };

            // Detect object type and structure
            AnalyzeStructure(sql, components);

            return components;
        }
        catch (Exception ex)
        {
            return Result.Fail(new Error("Failed to parse SQL definition.").CausedBy(ex));
        }
    }

    private static void AnalyzeStructure(string sql, SqlComponents components)
    {
        var upperSql = sql.ToUpperInvariant();

        // Detect CREATE statement type
        if (upperSql.Contains("CREATE OR REPLACE PROCEDURE"))
            components.ObjectType = SqlObjectType.Procedure;
        else if (upperSql.Contains("CREATE OR REPLACE FUNCTION"))
            components.ObjectType = SqlObjectType.Function;
        else if (upperSql.Contains("CREATE OR REPLACE VIEW"))
            components.ObjectType = SqlObjectType.View;
        else if (upperSql.Contains("CREATE OR REPLACE TABLE") || upperSql.Contains("CREATE TABLE"))
            components.ObjectType = SqlObjectType.Table;
        else if (upperSql.Contains("CREATE OR REPLACE TASK") || upperSql.Contains("CREATE TASK"))
            components.ObjectType = SqlObjectType.Task;
        else if (upperSql.Contains("CREATE OR REPLACE STREAM") || upperSql.Contains("CREATE STREAM"))
            components.ObjectType = SqlObjectType.Stream;
        else
            components.ObjectType = SqlObjectType.Unknown;

        // Store for reference
        components.NormalizedSql = sql;
    }
}

/// <summary>
/// Parsed SQL components for normalization.
/// </summary>
internal sealed class SqlComponents
{
    public string OriginalSql { get; set; } = string.Empty;
    public string NormalizedSql { get; set; } = string.Empty;
    public bool IsValid { get; set; }
    public SqlObjectType ObjectType { get; set; }
}

/// <summary>
/// SQL object types detected by the parser.
/// </summary>
internal enum SqlObjectType
{
    Unknown,
    Procedure,
    Function,
    View,
    Table,
    Task,
    Stream,
    Sequence,
    Stage,
    Pipe
}
