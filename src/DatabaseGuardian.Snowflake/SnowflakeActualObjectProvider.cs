using DatabaseGuardian.Core.Enums;
using DatabaseGuardian.Core.Extensions;
using DatabaseGuardian.Core.Interfaces;
using DatabaseGuardian.Core.Models;
using DatabaseGuardian.Snowflake.Options;
using FluentResults;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Snowflake.Data.Client;

namespace DatabaseGuardian.Snowflake;

internal sealed class SnowflakeActualObjectProvider(IOptions<SnowflakeOptions> options, ILogger<SnowflakeActualObjectProvider> logger) : IActualObjectProvider
{
    private const string QueryTypeFilter = "'CREATE', 'CREATE_TABLE', 'CREATE_TABLE_AS_SELECT', 'CREATE_TASK', 'CREATE_VIEW', 'ALTER', 'ALTER_TABLE', 'ALTER_TABLE_ADD_COLUMN', 'DROP', 'DROP_TASK'";

    private readonly SnowflakeOptions snowflakeOptions = options?.Value ?? throw new ArgumentNullException(nameof(options));
    private readonly ILogger<SnowflakeActualObjectProvider> logger = logger;

    private sealed record ObjectWorkItem(DatabaseObjectIdentifier Identifier, string QualifiedName, DateTimeOffset LastAltered, bool ShouldRetrieveDefinition);

    private sealed record QueryHistoryEntry(DateTimeOffset StartTime, string UserName, string QueryText);

    public async Task<Result<IReadOnlyCollection<ActualDatabaseObject>>> GetObjectsAsync(IReadOnlyCollection<DatabaseObjectIdentifier> identifiers, DateTimeOffset sinceDate, bool includeAllDefinitions, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(identifiers);

        if (identifiers.Count == 0)
            return Array.Empty<ActualDatabaseObject>();

        try
        {
            await using var connection = new SnowflakeDbConnection { ConnectionString = snowflakeOptions.ConnectionString };
            await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
            logger.LogDebug("Opened Snowflake connection for batch retrieval");

            var groupedIdentifiers = SnowflakeBatchingHelpers.GroupIdentifiersByDatabaseAndType(identifiers);
            var workItems = new Dictionary<DatabaseObjectIdentifier, ObjectWorkItem>();
            var timedOutIdentifiers = new HashSet<DatabaseObjectIdentifier>();

            foreach (var group in groupedIdentifiers)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var showResult = await GetShowInventoryAsync(connection, group, cancellationToken).ConfigureAwait(false);

                if (showResult.IsFailed)
                {
                    var error = showResult.Errors[0];

                    if (IsTimeout(error))
                    {
                        logger.LogWarning("Timeout retrieving SHOW inventory for group {Database}/{Type} after retry. Skipping {Count} object(s).", group.Database, group.Type, group.Identifiers.Count);
                        foreach (var identifier in group.Identifiers)
                            timedOutIdentifiers.Add(identifier);
                        continue;
                    }

                    logger.LogError("Failed to retrieve SHOW inventory for group {Database}/{Type}: {Error}", group.Database, group.Type, error.Message);
                    return Result.Fail(error);
                }

                var showInventory = showResult.Value;
                var argumentsByObjectKey = showInventory
                    .GroupBy(row => SnowflakeBatchingHelpers.BuildObjectKey(row.Database, row.Schema, row.Name), StringComparer.OrdinalIgnoreCase)
                    .ToDictionary(grouping => grouping.Key, grouping => grouping.First().Arguments, StringComparer.OrdinalIgnoreCase);

                var groupSchemas = group.Identifiers
                    .Select(identifier => identifier.Schema)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToArray();

                if (groupSchemas.Length == 0)
                    continue;

                var lastAlteredResult = await GetLastAlteredInventoryAsync(connection, group, groupSchemas, cancellationToken).ConfigureAwait(false);

                if (lastAlteredResult.IsFailed)
                {
                    var error = lastAlteredResult.Errors[0];

                    if (IsTimeout(error))
                    {
                        logger.LogWarning("Timeout retrieving LAST_ALTERED inventory for group {Database}/{Type} after retry. Skipping {Count} object(s).", group.Database, group.Type, group.Identifiers.Count);
                        foreach (var identifier in group.Identifiers)
                            timedOutIdentifiers.Add(identifier);
                        continue;
                    }

                    logger.LogError("Failed to retrieve LAST_ALTERED inventory for group {Database}/{Type}: {Error}", group.Database, group.Type, error.Message);
                    return Result.Fail(error);
                }

                var lastAlteredByObjectKey = lastAlteredResult.Value;

                foreach (var identifier in group.Identifiers)
                {
                    if (timedOutIdentifiers.Contains(identifier))
                        continue;

                    var key = SnowflakeBatchingHelpers.BuildObjectKey(identifier.Database, identifier.Schema, identifier.Name);

                    if (!lastAlteredByObjectKey.TryGetValue(key, out var lastAltered))
                    {
                        logger.LogWarning("Snowflake object {ObjectIdentifier} was not found in LAST_ALTERED metadata. Skipping.", identifier);
                        continue;
                    }

                    var qualifiedNameResult = ResolveQualifiedNameForDdl(identifier, argumentsByObjectKey);

                    if (qualifiedNameResult.IsFailed)
                    {
                        var error = qualifiedNameResult.Errors[0];

                        if (IsNotFound(error))
                        {
                            logger.LogWarning("Snowflake object {ObjectIdentifier} signature could not be resolved from SHOW output. Skipping.", identifier);
                            continue;
                        }

                        return Result.Fail(error);
                    }

                    var shouldRetrieveDefinition = includeAllDefinitions || lastAltered > sinceDate;
                    workItems[identifier] = new ObjectWorkItem(identifier, qualifiedNameResult.Value, lastAltered, shouldRetrieveDefinition);
                }
            }

            var definitionsByIdentifier = new Dictionary<DatabaseObjectIdentifier, string>();
            var changedWorkItems = workItems.Values.Where(item => item.ShouldRetrieveDefinition).ToArray();

            foreach (var workItem in changedWorkItems)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var descriptor = SnowflakeBatchingHelpers.GetMetadataDescriptor(workItem.Identifier.Type);
                var ddlResult = await GetSingleDefinitionAsync(connection, descriptor.DdlObjectType, workItem.QualifiedName, cancellationToken).ConfigureAwait(false);

                if (ddlResult.IsFailed)
                {
                    var error = ddlResult.Errors[0];

                    if (IsTimeout(error))
                    {
                        logger.LogWarning("Timeout retrieving DDL for {ObjectIdentifier}. Skipping.", workItem.Identifier);
                        timedOutIdentifiers.Add(workItem.Identifier);
                        continue;
                    }

                    logger.LogError("Failed retrieving DDL for {ObjectIdentifier}: {Error}", workItem.Identifier, error.Message);
                    return Result.Fail(error);
                }

                var ddl = ddlResult.Value;

                if (string.IsNullOrWhiteSpace(ddl))
                {
                    logger.LogWarning("Snowflake object {ObjectIdentifier} returned empty DDL. Skipping.", workItem.Identifier);
                    continue;
                }

                definitionsByIdentifier[workItem.Identifier] = ddl;
            }

            var lastAlteredByIdentifier = new Dictionary<DatabaseObjectIdentifier, string?>(workItems.Count);
            var objectsForAttribution = changedWorkItems
                .Where(item => definitionsByIdentifier.ContainsKey(item.Identifier) && !timedOutIdentifiers.Contains(item.Identifier))
                .ToArray();

            if (objectsForAttribution.Length > 0)
            {
                var allHistoryEntries = new List<QueryHistoryEntry>();
                var databaseGroups = objectsForAttribution.GroupBy(item => item.Identifier.Database, StringComparer.OrdinalIgnoreCase);

                foreach (var dbGroup in databaseGroups)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    var timestamps = dbGroup.Select(item => item.LastAltered).ToArray();
                    var timeWindows = SnowflakeBatchingHelpers.SplitIntoTimeWindows(timestamps);

                    foreach (var window in timeWindows)
                    {
                        cancellationToken.ThrowIfCancellationRequested();

                        var historyResult = await GetQueryHistoryAsync(connection, window.Start, window.End, dbGroup.Key, cancellationToken).ConfigureAwait(false);

                        if (historyResult.IsFailed)
                        {
                            var error = historyResult.Errors[0];

                            if (!IsTimeout(error))
                            {
                                logger.LogError("Failed retrieving query history attribution batch for {Database}: {Error}", dbGroup.Key, error.Message);
                                return Result.Fail(error);
                            }

                            logger.LogWarning("Timeout retrieving query history for {Database} window {Start} to {End}. Skipping batch.", dbGroup.Key, window.Start, window.End);
                            continue;
                        }

                        allHistoryEntries.AddRange(historyResult.Value);
                    }
                }

                foreach (var workItem in objectsForAttribution)
                    lastAlteredByIdentifier[workItem.Identifier] = FindLastAlteredBy(allHistoryEntries, workItem.Identifier);
            }

            var actualObjects = new List<ActualDatabaseObject>(identifiers.Count);

            foreach (var identifier in identifiers)
            {
                if (!workItems.TryGetValue(identifier, out var workItem))
                    continue;

                if (timedOutIdentifiers.Contains(identifier))
                {
                    logger.LogWarning("Timeout retrieving {ObjectIdentifier} on retry attempt. Skipping.", identifier);
                    continue;
                }

                if (!workItem.ShouldRetrieveDefinition)
                {
                    actualObjects.Add(new ActualDatabaseObject(identifier, string.Empty, workItem.LastAltered, null, IsAltered: false));
                    continue;
                }

                if (!definitionsByIdentifier.TryGetValue(identifier, out var definition))
                    continue;

                lastAlteredByIdentifier.TryGetValue(identifier, out var lastAlteredBy);
                var normalizedLastAlteredBy = string.IsNullOrWhiteSpace(lastAlteredBy) ? null : lastAlteredBy;

                actualObjects.Add(new ActualDatabaseObject(identifier, definition, workItem.LastAltered, normalizedLastAlteredBy, IsAltered: workItem.LastAltered > sinceDate));
            }

            logger.LogInformation("Retrieved {RetrievedCount} Snowflake object(s) out of {RequestedCount} requested", actualObjects.Count, identifiers.Count);
            return actualObjects;
        }
        catch (Exception exception)
        {
            return Result.Fail(new Error("Failed to retrieve objects from Snowflake.").CausedBy(exception));
        }
    }

    private async Task<Result<IReadOnlyCollection<ShowInventoryRow>>> GetShowInventoryAsync(SnowflakeDbConnection connection, SnowflakeBatchingHelpers.IdentifierGroup group, CancellationToken cancellationToken)
    {
        var results = new List<ShowInventoryRow>();
        const int pageSize = 10000;

        var fromName = default(string);

        while (true)
        {
            var sql = SnowflakeBatchingHelpers.BuildShowCommand(group.Type, group.Database, pageSize, fromName);
            var pageResult = await ExecuteShowPageAsync(connection, sql, group.Type, cancellationToken).ConfigureAwait(false);

            if (pageResult.IsFailed)
            {
                var error = pageResult.Errors[0];

                if (IsTimeout(error))
                {
                    var retryResult = await ExecuteShowPageAsync(connection, sql, group.Type, cancellationToken).ConfigureAwait(false);

                    if (retryResult.IsFailed)
                        return Result.Fail(retryResult.Errors);

                    pageResult = retryResult;
                }
                else
                {
                    return Result.Fail(error);
                }
            }

            var page = pageResult.Value.ToArray();

            if (page.Length == 0)
                break;

            results.AddRange(page);

            if (page.Length < pageSize)
                break;

            fromName = page[^1].Name;
        }

        logger.LogDebug("Loaded SHOW inventory for group {Database}/{Type}. Rows: {Count}", group.Database, group.Type, results.Count);
        return results;
    }

    private async Task<Result<IReadOnlyCollection<ShowInventoryRow>>> ExecuteShowPageAsync(SnowflakeDbConnection connection, string sql, DatabaseObjectType type, CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.CommandTimeout = 15;

        try
        {
            logger.LogDebug("Executing SHOW page query with SQL: {Sql}", sql);
            await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
            var rows = new List<ShowInventoryRow>();

            while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                var database = GetRequiredString(reader, "catalog_name");
                var schema = GetRequiredString(reader, "schema_name");
                var name = GetRequiredString(reader, "name");
                var arguments = type is DatabaseObjectType.Procedure or DatabaseObjectType.Function
                    ? GetOptionalString(reader, "arguments")
                    : null;

                rows.Add(new ShowInventoryRow(database, schema, name, arguments));
            }

            return rows;
        }
        catch (SnowflakeDbException exception) when (IsTimeout(exception))
        {
            logger.LogWarning("Timeout retrieving SHOW metadata using SQL: {Sql}", sql);
            return Result.Fail(new Error($"Timeout retrieving SHOW metadata using SQL '{sql}'.").CausedBy(exception).WithMetadata("Timeout", true));
        }
    }

    private async Task<Result<Dictionary<string, DateTimeOffset>>> GetLastAlteredInventoryAsync(SnowflakeDbConnection connection, SnowflakeBatchingHelpers.IdentifierGroup group, IReadOnlyCollection<string> schemas, CancellationToken cancellationToken)
    {
        var sql = SnowflakeBatchingHelpers.BuildBatchLastAlteredQuery(group.Type, group.Database, schemas);
        var attemptResult = await ExecuteLastAlteredBatchAsync(connection, group.Database, sql, cancellationToken).ConfigureAwait(false);

        if (attemptResult.IsSuccess)
            return attemptResult.Value;

        if (!IsTimeout(attemptResult.Errors[0]))
            return Result.Fail(attemptResult.Errors);

        var retryResult = await ExecuteLastAlteredBatchAsync(connection, group.Database, sql, cancellationToken).ConfigureAwait(false);
        return retryResult;
    }

    private async Task<Result<Dictionary<string, DateTimeOffset>>> ExecuteLastAlteredBatchAsync(SnowflakeDbConnection connection, string database, string sql, CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.CommandTimeout = 15;

        try
        {
            logger.LogDebug("Executing LAST_ALTERED batch query for database {Database} with SQL: {Sql}", database, sql);
            await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
            var values = new Dictionary<string, DateTimeOffset>(StringComparer.OrdinalIgnoreCase);

            while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                var schema = GetRequiredString(reader, "OBJECT_SCHEMA");
                var name = GetRequiredString(reader, "OBJECT_NAME");
                var lastAltered = GetRequiredDateTimeOffset(reader, "LAST_ALTERED");
                var key = SnowflakeBatchingHelpers.BuildObjectKey(database, schema, name);
                values[key] = lastAltered;
            }

            return values;
        }
        catch (SnowflakeDbException exception) when (IsTimeout(exception))
        {
            logger.LogWarning("Timeout retrieving LAST_ALTERED metadata using SQL: {Sql}", sql);
            return Result.Fail(new Error($"Timeout retrieving LAST_ALTERED metadata using SQL '{sql}'.").CausedBy(exception).WithMetadata("Timeout", true));
        }
    }

    private async Task<Result<string>> GetSingleDefinitionAsync(SnowflakeDbConnection connection, string ddlObjectType, string qualifiedName, CancellationToken cancellationToken)
    {
        var sql = SnowflakeBatchingHelpers.BuildGetDdlQuery(ddlObjectType, qualifiedName);

        for (var attempt = 0; attempt < 2; attempt++)
        {
            await using var command = connection.CreateCommand();
            command.CommandText = sql;
            command.CommandTimeout = 15;

            try
            {
                logger.LogDebug("Executing DDL retrieval for object {QualifiedName} with SQL: {Sql}", qualifiedName, sql);
                var scalar = await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
                return scalar is DBNull or null ? string.Empty : Convert.ToString(scalar) ?? string.Empty;
            }
            catch (SnowflakeDbException exception) when (IsTimeout(exception) && attempt == 0)
            {
                // retry once
            }
            catch (SnowflakeDbException exception) when (IsTimeout(exception))
            {
                return Result.Fail(new Error($"Timeout retrieving DDL for '{qualifiedName}'.").CausedBy(exception).WithMetadata("Timeout", true));
            }
        }

        logger.LogWarning("Timeout retrieving DDL for '{QualifiedName}' after retry.", qualifiedName);
        return Result.Fail(new Error($"Timeout retrieving DDL for '{qualifiedName}' after retry.").WithMetadata("Timeout", true));
    }

    private async Task<Result<IReadOnlyCollection<QueryHistoryEntry>>> GetQueryHistoryAsync(SnowflakeDbConnection connection, DateTimeOffset start, DateTimeOffset end, string? databaseName, CancellationToken cancellationToken)
    {
        var sql = BuildQueryHistorySql(start, end, databaseName);
        var attemptResult = await ExecuteQueryHistoryAsync(connection, sql, cancellationToken).ConfigureAwait(false);

        if (attemptResult.IsSuccess)
            return attemptResult;

        if (!IsTimeout(attemptResult.Errors[0]))
            return Result.Fail(attemptResult.Errors);

        return await ExecuteQueryHistoryAsync(connection, sql, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<IReadOnlyCollection<QueryHistoryEntry>>> ExecuteQueryHistoryAsync(SnowflakeDbConnection connection, string sql, CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.CommandTimeout = 60;

        try
        {
            logger.LogDebug("Executing query history retrieval with SQL: {Sql}", sql);
            await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
            var rows = new List<QueryHistoryEntry>();

            while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                var userName = GetOptionalString(reader, "USER_NAME") ?? string.Empty;
                var queryText = GetOptionalString(reader, "QUERY_TEXT") ?? string.Empty;
                var startTime = GetRequiredDateTimeOffset(reader, "START_TIME");
                rows.Add(new QueryHistoryEntry(startTime, userName, queryText));
            }

            return rows;
        }
        catch (SnowflakeDbException exception) when (IsTimeout(exception))
        {
            logger.LogWarning("Timeout retrieving query history attribution batch using SQL: {Sql}", sql);
            return Result.Fail(new Error("Timeout retrieving query history attribution batch.").CausedBy(exception).WithMetadata("Timeout", true));
        }
    }

    private static Result<string> ResolveQualifiedNameForDdl(DatabaseObjectIdentifier identifier, IReadOnlyDictionary<string, string?> argumentsByObjectKey)
    {
        if (identifier.Signature is not null)
            return identifier.FullyQualifiedName;

        if (identifier.Type is not (DatabaseObjectType.Procedure or DatabaseObjectType.Function))
            return identifier.FullyQualifiedName;

        var key = SnowflakeBatchingHelpers.BuildObjectKey(identifier.Database, identifier.Schema, identifier.Name);

        if (!argumentsByObjectKey.TryGetValue(key, out var arguments))
            return Result.Fail(new Error($"Unable to resolve signature for object '{identifier.FullyQualifiedName}' from SHOW output.").WithMetadata("NotFound", true));

        var signature = SnowflakeBatchingHelpers.NormalizeSignatureFromShowArguments(arguments);
        return $"{identifier.Database}.{identifier.Schema}.{identifier.Name}{signature}";
    }

    private string? FindLastAlteredBy(IReadOnlyCollection<QueryHistoryEntry> historyEntries, DatabaseObjectIdentifier identifier)
    {
        foreach (var historyEntry in historyEntries)
        {
            if (!QueryTextMatchesIdentifier(historyEntry.QueryText, identifier))
                continue;

            logger.LogDebug("Matched query history entry for object {ObjectIdentifier} at {StartTime} by {UserName}", identifier, historyEntry.StartTime.ToDefaultOutputString(), historyEntry.UserName);
            return historyEntry.UserName;
        }

        return null;
    }

    private static bool QueryTextMatchesIdentifier(string queryText, DatabaseObjectIdentifier identifier)
    {
        if (string.IsNullOrWhiteSpace(queryText))
            return false;

        var upper = queryText.ToUpperInvariant();
        var name = identifier.Name.ToUpperInvariant();

        if (!upper.Contains(name, StringComparison.Ordinal))
            return false;

        var schema = identifier.Schema.ToUpperInvariant();
        var database = identifier.Database.ToUpperInvariant();

        return upper.Contains(schema, StringComparison.Ordinal) || upper.Contains(database, StringComparison.Ordinal);
    }

    private static string BuildQueryHistorySql(DateTimeOffset start, DateTimeOffset end, string? databaseName = null)
    {
        var databaseFilter = string.IsNullOrWhiteSpace(databaseName)
            ? string.Empty
            : $"\n          AND DATABASE_NAME = '{databaseName.Replace("'", "''")}'";

        return $"""
        SELECT USER_NAME, START_TIME, QUERY_TEXT
        FROM SNOWFLAKE.ACCOUNT_USAGE.QUERY_HISTORY
        WHERE START_TIME BETWEEN '{start.UtcDateTime:yyyy-MM-dd HH:mm:ss} +00:00'::TIMESTAMP_LTZ AND '{end.UtcDateTime:yyyy-MM-dd HH:mm:ss} +00:00'::TIMESTAMP_LTZ
          AND EXECUTION_STATUS = 'SUCCESS'
          AND QUERY_TYPE IN ({QueryTypeFilter}){databaseFilter}
        ORDER BY START_TIME DESC
        LIMIT 10000
        """;
    }

    private static DateTimeOffset GetRequiredDateTimeOffset(System.Data.Common.DbDataReader reader, string columnName)
    {
        var value = reader.GetValue(GetOrdinal(reader, columnName));

        if (value is DateTimeOffset dateTimeOffset)
            return dateTimeOffset;

        if (value is DateTime dateTime)
            return new DateTimeOffset(dateTime, TimeSpan.Zero);

        return DateTimeOffset.TryParse(Convert.ToString(value), out var parsed)
            ? parsed
            : throw new InvalidOperationException($"Unable to parse DateTimeOffset column '{columnName}' from value '{value}'.");
    }

    private static string GetRequiredString(System.Data.Common.DbDataReader reader, string columnName, bool throwWhenMissing = true)
    {
        var ordinal = GetOrdinal(reader, columnName, throwWhenMissing);

        if (ordinal < 0)
            return string.Empty;

        var value = reader.GetValue(ordinal);

        if (value is DBNull or null)
            throw new InvalidOperationException($"Required column '{columnName}' had a null value.");

        return Convert.ToString(value) ?? string.Empty;
    }

    private static string? GetOptionalString(System.Data.Common.DbDataReader reader, string columnName)
    {
        var ordinal = GetOrdinal(reader, columnName, throwWhenMissing: false);

        if (ordinal < 0)
            return null;

        var value = reader.GetValue(ordinal);
        return value is DBNull or null ? null : Convert.ToString(value);
    }

    private static int GetOrdinal(System.Data.Common.DbDataReader reader, string columnName, bool throwWhenMissing = true)
    {
        for (var index = 0; index < reader.FieldCount; index++)
        {
            if (string.Equals(reader.GetName(index), columnName, StringComparison.OrdinalIgnoreCase))
                return index;
        }

        if (!throwWhenMissing)
            return -1;

        throw new InvalidOperationException($"Column '{columnName}' was not found in Snowflake result set.");
    }

    private static bool IsTimeout(SnowflakeDbException exception) =>
        exception.Message.Contains("timeout", StringComparison.OrdinalIgnoreCase) ||
        (exception.Message.Contains("SQL execution canceled", StringComparison.OrdinalIgnoreCase) &&
         exception.SqlState.Contains("57014", StringComparison.OrdinalIgnoreCase));

    private static bool IsTimeout(IError error) => error.Metadata.ContainsKey("Timeout");

    private static bool IsNotFound(IError error) => error.Metadata.ContainsKey("NotFound");

    private sealed record ShowInventoryRow(string Database, string Schema, string Name, string? Arguments);
}
