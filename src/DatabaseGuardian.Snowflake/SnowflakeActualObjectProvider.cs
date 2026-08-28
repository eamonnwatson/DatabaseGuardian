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
    private readonly SnowflakeOptions snowflakeOptions = options?.Value ?? throw new ArgumentNullException(nameof(options));
    private readonly ILogger<SnowflakeActualObjectProvider> logger = logger;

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

            var actualObjects = new List<ActualDatabaseObject>(identifiers.Count);
            var queue = new Queue<(DatabaseObjectIdentifier Identifier, bool IsRetry)>(identifiers.Select(id => (id, false)));

            while (queue.Count > 0)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var (identifier, isRetry) = queue.Dequeue();
                var objectResult = await GetObjectAsync(connection, identifier, sinceDate, includeAllDefinitions, cancellationToken).ConfigureAwait(false);

                if (objectResult.IsSuccess)
                {
                    logger.LogInformation("Retrieved Snowflake object {ObjectIdentifier} Last Altered: {LastAltered}, Last Altered By: {LastAlteredBy}, Is Altered: {IsAltered}", identifier, objectResult.Value.LastAltered?.ToDefaultOutputString() ?? "Unknown", objectResult.Value.LastAlteredBy ?? "Unknown", objectResult.Value.IsAltered);
                    actualObjects.Add(objectResult.Value);
                    continue;
                }

                var error = objectResult.Errors[0];

                if (IsNotFound(error))
                {
                    logger.LogWarning("Snowflake object {ObjectIdentifier} was not found. Skipping.", identifier);
                    continue;
                }

                if (IsTimeout(error))
                {
                    if (!isRetry)
                    {
                        logger.LogWarning("Timeout retrieving {ObjectIdentifier}. Re-queuing for one retry.", identifier);
                        queue.Enqueue((identifier, true));
                    }
                    else
                    {
                        logger.LogWarning("Timeout retrieving {ObjectIdentifier} on retry attempt. Skipping.", identifier);
                    }
                    continue;
                }

                logger.LogError("Failed to retrieve Snowflake object {ObjectIdentifier}: {Error}", identifier, error.Message);
                return Result.Fail(error);
            }

            logger.LogInformation("Retrieved {RetrievedCount} Snowflake object(s) out of {RequestedCount} requested", actualObjects.Count, identifiers.Count);
            return actualObjects;
        }
        catch (Exception exception)
        {
            return Result.Fail(new Error("Failed to retrieve objects from Snowflake.").CausedBy(exception));
        }
    }

    private async Task<Result<ActualDatabaseObject>> GetObjectAsync(SnowflakeDbConnection connection, DatabaseObjectIdentifier identifier, DateTimeOffset sinceDate, bool includeAllDefinitions, CancellationToken cancellationToken)
    {
        var lastAlteredResult = await GetLastAlteredAsync(connection, identifier, cancellationToken).ConfigureAwait(false);

        if (lastAlteredResult.IsFailed)
            return Result.Fail(lastAlteredResult.Errors);

        var lastAltered = lastAlteredResult.Value;
        var shouldRetrieveDefinition = includeAllDefinitions || lastAltered > sinceDate;

        if (!shouldRetrieveDefinition)
        {
            logger.LogDebug("Object {ObjectIdentifier} has not changed since {SinceDate}. Last altered: {LastAltered}", identifier, sinceDate.ToDefaultOutputString(), lastAltered.ToDefaultOutputString());
            return new ActualDatabaseObject(identifier, string.Empty, lastAltered, null, IsAltered: false);
        }

        logger.LogDebug("Object {ObjectIdentifier} Last Altered: {LastAltered}", identifier, lastAltered.ToDefaultOutputString());

        var definitionResult = await GetDefinitionAsync(connection, identifier, cancellationToken).ConfigureAwait(false);

        if (definitionResult.IsFailed)
        {
            logger.LogWarning("Snowflake object {ObjectIdentifier} was not found while retrieving DDL", identifier);
            return Result.Fail(definitionResult.Errors);
        }

        var definition = definitionResult.Value;

        var lastAlteredByResult = await GetLastAlteredByAsync(connection, identifier, lastAltered, cancellationToken).ConfigureAwait(false);

        if (lastAlteredByResult.IsFailed && !IsTimeout(lastAlteredByResult.Errors[0]))
        {
            logger.LogError("Failed to retrieve last altered user for {ObjectIdentifier}: {Error}", identifier, lastAlteredByResult.Errors[0].Message);
            return Result.Fail(lastAlteredByResult.Errors);
        }

        if (lastAlteredByResult.IsFailed)
            logger.LogWarning("Unable to retrieve last altered user for {ObjectIdentifier}: {Error}. Defaulting to unknown", identifier, lastAlteredByResult.Errors[0].Message);

        var lastAlteredBy =
            lastAlteredByResult.IsSuccess && !string.IsNullOrWhiteSpace(lastAlteredByResult.Value)
                ? lastAlteredByResult.Value
                : null;

        logger.LogDebug("Object {ObjectIdentifier} Last Altered By: {LastAlteredBy}", identifier, lastAlteredBy ?? "Unknown");

        return new ActualDatabaseObject(identifier, definition, lastAltered, lastAlteredBy, IsAltered: lastAltered > sinceDate);
    }

    private async Task<Result<DateTimeOffset>> GetLastAlteredAsync(SnowflakeDbConnection connection, DatabaseObjectIdentifier identifier, CancellationToken cancellationToken)
    {
        var query = BuildLastAlteredQuery(identifier);

        if (query is null)
            return Result.Fail(new Error($"Object type '{identifier.Type}' is not supported for LAST_ALTERED retrieval."));

        await using var command = connection.CreateCommand();
        command.CommandText = query;
        command.CommandTimeout = 15;

        logger.LogDebug("Retrieving last altered timestamp for {ObjectIdentifier} using SQL: {Sql}", identifier, command.CommandText);

        try
        {
            var result = await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);

            if (result is DBNull or null)
            {
                logger.LogDebug("Object {ObjectIdentifier} was not found in Snowflake metadata", identifier);
                return Result.Fail(new Error($"Object '{identifier.FullyQualifiedName}' was not found in Snowflake.").WithMetadata("NotFound", true));
            }

            if (result is DateTime dt)
                return new DateTimeOffset(dt, TimeSpan.Zero);

            if (result is DateTimeOffset dto)
                return dto;

            return DateTimeOffset.TryParse(Convert.ToString(result), out var parsed)
                ? parsed
                : Result.Fail(new Error($"Unable to parse LAST_ALTERED value '{result}' for object '{identifier.FullyQualifiedName}'."));

        }
        catch (SnowflakeDbException ex) when (ex.Message.Contains("timeout", StringComparison.OrdinalIgnoreCase) ||
                                              (ex.Message.Contains("SQL execution canceled", StringComparison.OrdinalIgnoreCase) && ex.SqlState.Contains("57014")))
        {
            //Timed out
            logger.LogWarning("Timeout retrieving LAST_ALTERED for {ObjectIdentifier}", identifier);
            return Result.Fail(new Error($"Timeout retrieving LAST_ALTERED for object '{identifier.FullyQualifiedName}'.").CausedBy(ex).WithMetadata("Timeout", true));
        }
    }


    private async Task<Result<string>> GetDefinitionAsync(SnowflakeDbConnection connection, DatabaseObjectIdentifier identifier, CancellationToken cancellationToken)
    {
        var objectTypeName = GetDdlObjectTypeName(identifier.Type);
        var fullyQualifiedName = await ResolveFullyQualifiedNameForDdlAsync(connection, identifier, cancellationToken).ConfigureAwait(false);

        if (fullyQualifiedName is null)
            return Result.Fail(new Error($"Unable to resolve fully qualified name for object '{identifier.FullyQualifiedName}'."));

        var ddlSql = $"SELECT GET_DDL('{objectTypeName}', '{EscapeIdentifier(fullyQualifiedName)}')";

        logger.LogDebug("Retrieving DDL for {ObjectIdentifier} using SQL: {DdlSql}", identifier, ddlSql);

        await using var command = connection.CreateCommand();
        command.CommandText = ddlSql;
        command.CommandTimeout = 15;

        try
        {
            var result = await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);

            return
                result is DBNull or null ?
                Result.Fail(new Error($"Unable to retrieve DDL for object '{identifier.FullyQualifiedName}'.")) :
                Convert.ToString(result)!;

        }
        catch (SnowflakeDbException ex) when (ex.Message.Contains("timeout", StringComparison.OrdinalIgnoreCase) ||
                                              (ex.Message.Contains("SQL execution canceled", StringComparison.OrdinalIgnoreCase) && ex.SqlState.Contains("57014")))
        {
            //Timed out
            logger.LogWarning("Timeout retrieving DDL for {ObjectIdentifier}", identifier);
            return Result.Fail(new Error($"Timeout retrieving DDL for object '{identifier.FullyQualifiedName}'.").CausedBy(ex).WithMetadata("Timeout", true));
        }

    }

    private static async Task<string?> ResolveFullyQualifiedNameForDdlAsync(SnowflakeDbConnection connection, DatabaseObjectIdentifier identifier, CancellationToken cancellationToken)
    {
        if (identifier.Signature is not null)
            return identifier.FullyQualifiedName;

        if (identifier.Type is not (DatabaseObjectType.Procedure or DatabaseObjectType.Function))
            return identifier.FullyQualifiedName;

        var (schemaTable, schemaCol, nameCol, argCol) = identifier.Type switch
        {
            DatabaseObjectType.Procedure => ("INFORMATION_SCHEMA.PROCEDURES", "PROCEDURE_SCHEMA", "PROCEDURE_NAME", "ARGUMENT_SIGNATURE"),
            _ => ("INFORMATION_SCHEMA.FUNCTIONS", "FUNCTION_SCHEMA", "FUNCTION_NAME", "ARGUMENT_SIGNATURE")
        };

        var db = EscapeIdentifier(identifier.Database);
        var schema = EscapeIdentifier(identifier.Schema);
        var name = EscapeIdentifier(identifier.Name);

        await using var command = connection.CreateCommand();
        command.CommandText = $"SELECT {argCol} FROM {db}.{schemaTable} WHERE {schemaCol} = '{schema}' AND {nameCol} = '{name}' LIMIT 1";
        command.CommandTimeout = 15;

        var result = await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);

        if (result is DBNull or null)
            return null;

        var signature = StripParameterNames(Convert.ToString(result));
        return $"{identifier.Database}.{identifier.Schema}.{identifier.Name}{signature}";
    }

    private async Task<Result<string>> GetLastAlteredByAsync(SnowflakeDbConnection connection, DatabaseObjectIdentifier identifier, DateTimeOffset? lastAltered, CancellationToken cancellationToken)
    {
        var name = EscapeIdentifier(identifier.Name);

        var timeFilter = lastAltered.HasValue
            ? $"START_TIME BETWEEN DATEADD('hour', -1, '{lastAltered.Value.UtcDateTime:yyyy-MM-dd HH:mm:ss} +00:00'::TIMESTAMP_LTZ) AND DATEADD('hour', 1, '{lastAltered.Value.UtcDateTime:yyyy-MM-dd HH:mm:ss} +00:00'::TIMESTAMP_LTZ)"
            : "START_TIME >= DATEADD('day', -30, CURRENT_TIMESTAMP())";

        await using var command = connection.CreateCommand();

        command.CommandTimeout = 15;
        command.CommandText = $"""
            SELECT USER_NAME
            FROM SNOWFLAKE.ACCOUNT_USAGE.QUERY_HISTORY
            WHERE 
                {timeFilter} AND
                EXECUTION_STATUS = 'SUCCESS' AND 
                QUERY_TYPE       IN ('CREATE', 'CREATE_TABLE', 'CREATE_TABLE_AS_SELECT', 'CREATE_TASK', 'CREATE_VIEW', 'ALTER', 'ALTER_TABLE', 'ALTER_TABLE_ADD_COLUMN', 'DROP', 'DROP_TASK') AND
                CONTAINS(UPPER(QUERY_TEXT), UPPER('{name}'))
            ORDER BY START_TIME DESC
            LIMIT 1
            """;

        logger.LogDebug("Retrieving last altered user for {ObjectIdentifier} using SQL: {Sql}", identifier, command.CommandText);

        try
        {
            var result = await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
            return result is DBNull or null ? string.Empty : Convert.ToString(result) ?? string.Empty;
        }
        catch (SnowflakeDbException ex) when (ex.Message.Contains("timeout", StringComparison.OrdinalIgnoreCase) ||
                                              (ex.Message.Contains("SQL execution canceled", StringComparison.OrdinalIgnoreCase) && ex.SqlState.Contains("57014")))
        {
            logger.LogWarning("Timeout retrieving last altered user for {ObjectIdentifier}", identifier);
            return Result.Fail(new Error($"Timeout retrieving last altered user for object '{identifier.FullyQualifiedName}'.").CausedBy(ex).WithMetadata("Timeout", true));
        }
    }

    private static string? BuildLastAlteredQuery(DatabaseObjectIdentifier identifier)
    {
        var db = EscapeIdentifier(identifier.Database);
        var schema = EscapeIdentifier(identifier.Schema);
        var name = EscapeIdentifier(identifier.Name);

        return identifier.Type switch
        {
            DatabaseObjectType.Table =>
                $"SELECT LAST_ALTERED FROM {db}.INFORMATION_SCHEMA.TABLES WHERE TABLE_SCHEMA = '{schema}' AND TABLE_NAME = '{name}' AND TABLE_TYPE = 'BASE TABLE'",

            DatabaseObjectType.View =>
                $"SELECT LAST_ALTERED FROM {db}.INFORMATION_SCHEMA.VIEWS WHERE TABLE_SCHEMA = '{schema}' AND TABLE_NAME = '{name}'",

            DatabaseObjectType.Procedure =>
                $"SELECT LAST_ALTERED FROM {db}.INFORMATION_SCHEMA.PROCEDURES WHERE PROCEDURE_SCHEMA = '{schema}' AND PROCEDURE_NAME = '{name}'",

            DatabaseObjectType.Function =>
                $"SELECT LAST_ALTERED FROM {db}.INFORMATION_SCHEMA.FUNCTIONS WHERE FUNCTION_SCHEMA = '{schema}' AND FUNCTION_NAME = '{name}'",

            DatabaseObjectType.Task =>
                $"SELECT LAST_ALTERED FROM {db}.INFORMATION_SCHEMA.TASKS WHERE TASK_SCHEMA = '{schema}' AND TASK_NAME = '{name}'",

            DatabaseObjectType.Stream =>
                $"SELECT LAST_ALTERED FROM {db}.INFORMATION_SCHEMA.STREAMS WHERE STREAM_SCHEMA = '{schema}' AND STREAM_NAME = '{name}'",

            DatabaseObjectType.Sequence =>
                $"SELECT LAST_ALTERED FROM {db}.INFORMATION_SCHEMA.SEQUENCES WHERE SEQUENCE_SCHEMA = '{schema}' AND SEQUENCE_NAME = '{name}'",

            DatabaseObjectType.Stage =>
                $"SELECT LAST_ALTERED FROM {db}.INFORMATION_SCHEMA.STAGES WHERE STAGE_SCHEMA = '{schema}' AND STAGE_NAME = '{name}'",

            DatabaseObjectType.Pipe =>
                $"SELECT LAST_ALTERED FROM {db}.INFORMATION_SCHEMA.PIPES WHERE PIPE_SCHEMA = '{schema}' AND PIPE_NAME = '{name}'",

            _ => null
        };
    }

    private static string GetDdlObjectTypeName(DatabaseObjectType type) => type switch
    {
        DatabaseObjectType.Table => "TABLE",
        DatabaseObjectType.View => "VIEW",
        DatabaseObjectType.Procedure => "PROCEDURE",
        DatabaseObjectType.Function => "FUNCTION",
        DatabaseObjectType.Task => "TASK",
        DatabaseObjectType.Stream => "STREAM",
        DatabaseObjectType.Sequence => "SEQUENCE",
        DatabaseObjectType.Stage => "STAGE",
        DatabaseObjectType.Pipe => "PIPE",
        _ => throw new NotSupportedException($"Object type '{type}' is not supported.")
    };

    private static bool IsTimeout(IError error) => error.Metadata.ContainsKey("Timeout");

    private static bool IsNotFound(IError error) => error.Metadata.ContainsKey("NotFound");

    private static string EscapeIdentifier(string value) => value.Replace("'", "''");

    // INFORMATION_SCHEMA returns signatures like "(P_CALLDATE VARCHAR, P_OTHER NUMBER)".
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
}
