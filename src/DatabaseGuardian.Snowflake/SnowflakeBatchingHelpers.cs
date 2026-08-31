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

    public static IReadOnlyCollection<IReadOnlyCollection<T>> ChunkBy<T>(IReadOnlyList<T> items, int batchSize)
    {
        ArgumentNullException.ThrowIfNull(items);

        var size = Math.Max(1, batchSize);
        var chunks = new List<IReadOnlyCollection<T>>((items.Count + size - 1) / size);

        for (var i = 0; i < items.Count; i += size)
            chunks.Add(items.Skip(i).Take(size).ToArray());

        return chunks;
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

    public static string BuildBatchGetDdlQuery(string ddlObjectType, IReadOnlyCollection<string> qualifiedNames)
    {
        ArgumentNullException.ThrowIfNull(qualifiedNames);

        if (qualifiedNames.Count == 0)
            throw new ArgumentException("At least one qualified name is required for GET_DDL batch query construction.", nameof(qualifiedNames));

        var valuesList = string.Join(", ", qualifiedNames.Select(name => $"('{EscapeIdentifier(name)}')"));
        return $"SELECT v.qualified_name, GET_DDL('{EscapeIdentifier(ddlObjectType)}', v.qualified_name) AS ddl FROM (VALUES {valuesList}) AS v(qualified_name)";
    }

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

    public static string? NormalizeSignatureFromShowArguments(string? arguments) => StripParameterNames(arguments);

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
