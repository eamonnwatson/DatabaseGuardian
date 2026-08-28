using DatabaseGuardian.Core.Comparison.Normalizers;
using DatabaseGuardian.Core.Comparison.Parsing;
using DatabaseGuardian.Core.Enums;
using DatabaseGuardian.Core.Interfaces;
using Microsoft.Extensions.Logging;
using System.Text.RegularExpressions;

namespace DatabaseGuardian.Core.Comparison;

internal sealed class SqlDefinitionNormalizer(ILogger<SqlDefinitionNormalizer> logger) : IDefinitionNormalizer
{
    private readonly ILogger<SqlDefinitionNormalizer> logger = logger;

    public string Normalize(DatabaseObjectType type, string definition)
    {
        ArgumentNullException.ThrowIfNull(definition);

        var sanitizedDefinition = definition.TrimStart('\uFEFF');

        try
        {
            return type switch
            {
                DatabaseObjectType.Procedure => NormalizeProcedureOrFunction(sanitizedDefinition),
                DatabaseObjectType.Function => NormalizeProcedureOrFunction(sanitizedDefinition),
                _ => NormalizeSqlLikeDefinition(sanitizedDefinition),
            };
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Enhanced normalization failed for {ObjectType}, falling back to basic normalization", type);
            return FallbackNormalization(sanitizedDefinition);
        }
    }

    /// <summary>
    /// Normalizes procedure and function definitions with special handling for Snowflake's AS '...' wrapper.
    /// </summary>
    private string NormalizeProcedureOrFunction(string definition)
    {
        var working = definition;

        // Step 1: Extract and unescape procedure/function body if wrapped in AS '...'
        if (ProcedureFunctionBodyExtractor.HasBodyWrapper(working))
        {
            logger.LogDebug("Extracting procedure/function body from AS '...' wrapper");
            working = ProcedureFunctionBodyExtractor.ExtractAndUnescapeBody(working);
        }

        // Step 2: Snowflake GET_DDL can include fully qualified names on CREATE line; strip database/schema for procedure name.
        working = RemoveProcedureQualificationOnCreateLine(working);

        // Step 3: Keep procedure body only through the final END keyword (without trailing semicolon or any extra text).
        working = TrimAfterFinalEndKeyword(working);

        // Step 4: Apply full SQL normalization pipeline
        return NormalizeSqlLikeDefinition(working);
    }

    private static string RemoveProcedureQualificationOnCreateLine(string definition)
    {
        var pattern = "(?im)^((?:\\uFEFF)?\\s*CREATE\\s+OR\\s+REPLACE\\s+PROCEDURE\\s+)(?:(?:\"[^\"\\r\\n]+\"|[A-Za-z0-9_$]+)\\s*\\.\\s*){1,2}((?:\"[^\"\\r\\n]+\"|[A-Za-z0-9_$]+)\\s*\\()";
        return Regex.Replace(definition, pattern, "$1$2", RegexOptions.None);
    }

    private static string TrimAfterFinalEndKeyword(string definition)
    {
        var matches = Regex.Matches(definition, @"\bEND\b", RegexOptions.IgnoreCase);
        if (matches.Count is 0)
            return definition;

        var finalEnd = matches[^1];
        return definition[..(finalEnd.Index + finalEnd.Length)];
    }

    /// <summary>
    /// Enhanced SQL normalization using the full pipeline:
    /// Parse → Normalize AST → Generate Canonical SQL.
    /// Falls back to basic normalization if parsing fails.
    /// </summary>
    private string NormalizeSqlLikeDefinition(string definition)
    {
        try
        {
            // Step 1: Parse SQL
            var parseResult = SnowflakeSqlParser.Parse(definition);

            if (parseResult.IsFailed)
            {
                var errorMessage = string.Join("; ", parseResult.Errors.Select(error => error.Message));
                logger.LogDebug("SQL parsing failed: {Error}, using fallback normalization", errorMessage);
                return FallbackNormalization(definition);
            }

            var components = parseResult.Value;

            // Step 2: Normalize the parsed components
            var normalizedSql = SqlAstNormalizer.Normalize(components);

            // Step 3: Generate canonical form
            var generateResult = CanonicalSqlGenerator.Generate(new SqlComponents
            {
                OriginalSql = definition,
                NormalizedSql = normalizedSql,
                IsValid = true,
                ObjectType = components.ObjectType
            });

            if (generateResult.IsFailed)
            {
                var errorMessage = string.Join("; ", generateResult.Errors.Select(e => e.Message));
                logger.LogDebug("Canonical SQL generation failed: {Error}, using fallback normalization", errorMessage);
                return FallbackNormalization(definition);
            }

            return generateResult.Value;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Enhanced normalization pipeline failed, using fallback");
            return FallbackNormalization(definition);
        }
    }

    /// <summary>
    /// Fallback normalization using basic line ending and whitespace handling.
    /// This is the original normalization logic, preserved for compatibility.
    /// </summary>
    private static string FallbackNormalization(string definition)
    {
        var newlineNormalized = definition
            .TrimStart('\uFEFF')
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
