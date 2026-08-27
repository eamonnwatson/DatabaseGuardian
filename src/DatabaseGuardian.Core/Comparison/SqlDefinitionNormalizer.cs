using DatabaseGuardian.Core.Comparison.Normalizers;
using DatabaseGuardian.Core.Comparison.Parsing;
using DatabaseGuardian.Core.Enums;
using DatabaseGuardian.Core.Interfaces;
using Microsoft.Extensions.Logging;

namespace DatabaseGuardian.Core.Comparison;

internal sealed class SqlDefinitionNormalizer : IDefinitionNormalizer
{
    private readonly ILogger<SqlDefinitionNormalizer>? _logger;

    public SqlDefinitionNormalizer(ILogger<SqlDefinitionNormalizer>? logger = null)
    {
        _logger = logger;
    }

    public string Normalize(DatabaseObjectType type, string definition)
    {
        ArgumentNullException.ThrowIfNull(definition);

        try
        {
            return type switch
            {
                DatabaseObjectType.Procedure => NormalizeProcedureOrFunction(definition),
                DatabaseObjectType.Function => NormalizeProcedureOrFunction(definition),
                _ => NormalizeSqlLikeDefinition(definition),
            };
        }
        catch (Exception ex)
        {
            _logger?.LogWarning(ex, "Enhanced normalization failed for {ObjectType}, falling back to basic normalization", type);
            return FallbackNormalization(definition);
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
            _logger?.LogDebug("Extracting procedure/function body from AS '...' wrapper");
            working = ProcedureFunctionBodyExtractor.ExtractAndUnescapeBody(working);
        }

        // Step 2: Apply full SQL normalization pipeline
        return NormalizeSqlLikeDefinition(working);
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
            var parser = new SnowflakeSqlParser(_logger);
            var parseResult = parser.Parse(definition);

            if (!parseResult.IsSuccess || parseResult.Components is null)
            {
                _logger?.LogDebug("SQL parsing failed: {Error}, using fallback normalization", parseResult.ErrorMessage);
                return FallbackNormalization(definition);
            }

            // Step 2: Normalize the parsed components
            var normalizedSql = SqlAstNormalizer.Normalize(parseResult.Components);

            // Step 3: Generate canonical form
            var generator = new CanonicalSqlGenerator(_logger);
            var canonical = generator.Generate(new SqlComponents
            {
                OriginalSql = definition,
                NormalizedSql = normalizedSql,
                IsValid = true,
                ObjectType = parseResult.Components.ObjectType
            });

            return canonical;
        }
        catch (Exception ex)
        {
            _logger?.LogWarning(ex, "Enhanced normalization pipeline failed, using fallback");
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
