using DatabaseGuardian.Core.Enums;
using DatabaseGuardian.Core.Models;

namespace DatabaseGuardian.Snowflake;

internal static class SnowflakeBatchingHelpers
{
    internal sealed record IdentifierGroup(string Database, DatabaseObjectType Type, IReadOnlyCollection<DatabaseObjectIdentifier> Identifiers);

    internal sealed record MetadataDescriptor(string ShowCommandType, string InformationSchemaTable, string InformationSchemaSchemaColumn, 
                                              string InformationSchemaNameColumn, string DdlObjectType, string? AdditionalPredicate = null, 
                                              bool UsesShowArguments = false);

    public static IReadOnlyCollection<IdentifierGroup> GroupIdentifiersByDatabaseAndType(IReadOnlyCollection<DatabaseObjectIdentifier> identifiers)
    {
        ArgumentNullException.ThrowIfNull(identifiers);

        return identifiers
            .GroupBy(identifier => (identifier.Database, identifier.Type), StringTupleComparer.OrdinalIgnoreCase)
            .Select(group => new IdentifierGroup(group.Key.Database, group.Key.Type, group.ToArray()))
            .ToArray();
    }

    public static MetadataDescriptor GetMetadataDescriptor(DatabaseObjectType type) => type switch
    {
        DatabaseObjectType.Table => new MetadataDescriptor("TABLES", "TABLES", "TABLE_SCHEMA", "TABLE_NAME", "TABLE", "TABLE_TYPE = 'BASE TABLE'"),
        DatabaseObjectType.View => new MetadataDescriptor("VIEWS", "VIEWS", "TABLE_SCHEMA", "TABLE_NAME", "VIEW"),
        DatabaseObjectType.Procedure => new MetadataDescriptor("PROCEDURES", "PROCEDURES", "PROCEDURE_SCHEMA", "PROCEDURE_NAME", "PROCEDURE", UsesShowArguments: true),
        DatabaseObjectType.Function => new MetadataDescriptor("USER FUNCTIONS", "FUNCTIONS", "FUNCTION_SCHEMA", "FUNCTION_NAME", "FUNCTION", UsesShowArguments: true),
        DatabaseObjectType.Task => new MetadataDescriptor("TASKS", "TASKS", "TASK_SCHEMA", "TASK_NAME", "TASK"),
        DatabaseObjectType.Stream => new MetadataDescriptor("STREAMS", "STREAMS", "STREAM_SCHEMA", "STREAM_NAME", "STREAM"),
        DatabaseObjectType.Sequence => new MetadataDescriptor("SEQUENCES", "SEQUENCES", "SEQUENCE_SCHEMA", "SEQUENCE_NAME", "SEQUENCE"),
        DatabaseObjectType.Stage => new MetadataDescriptor("STAGES", "STAGES", "STAGE_SCHEMA", "STAGE_NAME", "STAGE"),
        DatabaseObjectType.Pipe => new MetadataDescriptor("PIPES", "PIPES", "PIPE_SCHEMA", "PIPE_NAME", "PIPE"),
        _ => throw new NotSupportedException($"Object type '{type}' is not supported.")
    };

    public static string BuildShowCommand(DatabaseObjectType type, string database, int? limit = null, string? fromName = null)
    {
        var descriptor = GetMetadataDescriptor(type);
        var escapedDatabase = EscapeIdentifier(database);

        var sql = $"SHOW {descriptor.ShowCommandType} IN DATABASE {escapedDatabase}";

        if (limit.HasValue)
            sql += $" LIMIT {Math.Max(1, limit.Value)}";

        if (!string.IsNullOrWhiteSpace(fromName))
            sql += $" FROM '{EscapeIdentifier(fromName)}'";

        return sql;
    }

    public static string BuildBatchLastAlteredQuery(DatabaseObjectType type, string database, IReadOnlyCollection<string> schemas)
    {
        ArgumentNullException.ThrowIfNull(schemas);

        if (schemas.Count == 0)
            throw new ArgumentException("At least one schema is required for batch LAST_ALTERED query construction.", nameof(schemas));

        var descriptor = GetMetadataDescriptor(type);
        var escapedDatabase = EscapeIdentifier(database);
        var schemaList = string.Join(", ", schemas.Select(schema => $"'{EscapeIdentifier(schema)}'"));

        var sql =
            $"SELECT {descriptor.InformationSchemaSchemaColumn} AS OBJECT_SCHEMA, {descriptor.InformationSchemaNameColumn} AS OBJECT_NAME, LAST_ALTERED " +
            $"FROM {escapedDatabase}.INFORMATION_SCHEMA.{descriptor.InformationSchemaTable} " +
            $"WHERE {descriptor.InformationSchemaSchemaColumn} IN ({schemaList})";

        if (!string.IsNullOrWhiteSpace(descriptor.AdditionalPredicate))
            sql += $" AND {descriptor.AdditionalPredicate}";

        return sql;
    }

    public static string BuildGetDdlQuery(string ddlObjectType, string qualifiedName) =>
        $"SELECT GET_DDL('{EscapeIdentifier(ddlObjectType)}', '{EscapeIdentifier(qualifiedName)}') AS DDL";

    public static (DateTimeOffset Start, DateTimeOffset End)? CalculateQueryHistoryWindow(IReadOnlyCollection<DateTimeOffset> timestamps, TimeSpan? buffer = null)
    {
        ArgumentNullException.ThrowIfNull(timestamps);

        if (timestamps.Count == 0)
            return null;

        var min = timestamps.Min();
        var max = timestamps.Max();
        var rangeBuffer = buffer ?? TimeSpan.FromHours(1);

        return (min - rangeBuffer, max + rangeBuffer);
    }

    public static IReadOnlyCollection<(DateTimeOffset Start, DateTimeOffset End)> SplitIntoTimeWindows(IReadOnlyCollection<DateTimeOffset> timestamps, TimeSpan? maxWindowDuration = null, TimeSpan? buffer = null)
    {
        ArgumentNullException.ThrowIfNull(timestamps);

        if (timestamps.Count == 0)
            return [];

        var maxWindow = maxWindowDuration ?? TimeSpan.FromHours(24);
        var rangeBuffer = buffer ?? TimeSpan.FromHours(1);
        var sorted = timestamps.OrderBy(t => t).ToArray();

        var windows = new List<(DateTimeOffset Start, DateTimeOffset End)>();
        var chunkStart = sorted[0];
        var chunkEnd = sorted[0];

        for (var i = 1; i < sorted.Length; i++)
        {
            if (sorted[i] - chunkStart > maxWindow)
            {
                windows.Add((chunkStart - rangeBuffer, chunkEnd + rangeBuffer));
                chunkStart = sorted[i];
                chunkEnd = sorted[i];
            }
            else
            {
                chunkEnd = sorted[i];
            }
        }

        windows.Add((chunkStart - rangeBuffer, chunkEnd + rangeBuffer));
        return windows;
    }

    public static string? NormalizeSignatureFromShowArguments(string? arguments)
    {
        if (string.IsNullOrWhiteSpace(arguments))
            return arguments;

        var trimmed = arguments.Trim();

        // Snowflake SHOW PROCEDURES/FUNCTIONS returns "NAME(args) RETURN TYPE" — extract just "(args)".
        var start = trimmed.IndexOf('(');
        if (start > 0)
        {
            var end = trimmed.IndexOf(')', start);
            trimmed = end >= 0 ? trimmed[start..(end + 1)] : trimmed[start..];
        }

        return StripParameterNames(trimmed);
    }

    public static string BuildObjectKey(string database, string schema, string name) => $"{database}|{schema}|{name}".ToUpperInvariant();

    private static string EscapeIdentifier(string value) => value.Replace("'", "''");

    // SHOW and INFORMATION_SCHEMA return signatures like "(P_CALLDATE VARCHAR, P_OTHER NUMBER)".
    // GET_DDL requires type-only signatures like "(VARCHAR, NUMBER)".
    private static string? StripParameterNames(string? signature)
    {
        if (string.IsNullOrWhiteSpace(signature))
            return signature;

        var trimmed = signature.Trim();

        if (!trimmed.StartsWith('(') || !trimmed.EndsWith(')'))
            return trimmed;

        var inner = trimmed[1..^1].Trim();

        if (inner.Length == 0)
            return "()";

        var types = inner.Split(',', StringSplitOptions.TrimEntries)
                         .Select(param =>
                         {
                             var spaceIndex = param.LastIndexOf(' ');
                             return spaceIndex >= 0 ? param[(spaceIndex + 1)..] : param;
                         });

        return $"({string.Join(", ", types)})";
    }

    private sealed class StringTupleComparer : IEqualityComparer<(string Database, DatabaseObjectType Type)>
    {
        public static readonly StringTupleComparer OrdinalIgnoreCase = new();

        public bool Equals((string Database, DatabaseObjectType Type) x, (string Database, DatabaseObjectType Type) y) =>
            x.Type == y.Type && string.Equals(x.Database, y.Database, StringComparison.OrdinalIgnoreCase);

        public int GetHashCode((string Database, DatabaseObjectType Type) obj) =>
            HashCode.Combine(StringComparer.OrdinalIgnoreCase.GetHashCode(obj.Database), obj.Type);
    }
}
