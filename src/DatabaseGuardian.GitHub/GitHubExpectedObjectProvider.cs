using DatabaseGuardian.Core.Enums;
using DatabaseGuardian.Core.Interfaces;
using DatabaseGuardian.Core.Models;
using DatabaseGuardian.GitHub.Options;
using FluentResults;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Octokit;
using System.Collections.ObjectModel;

namespace DatabaseGuardian.GitHub;

internal sealed class GitHubExpectedObjectProvider(IOptions<GitHubOptions> options, ILogger<GitHubExpectedObjectProvider> logger) : IExpectedObjectProvider
{
    private static readonly ReadOnlyDictionary<string, DatabaseObjectType> FolderToObjectType =
        Enum.GetValues<DatabaseObjectType>()
            .ToDictionary(PluralFolderName, t => t, StringComparer.OrdinalIgnoreCase).AsReadOnly();

    private readonly GitHubOptions githubOptions = options?.Value ?? throw new ArgumentNullException(nameof(options));
    private readonly ILogger<GitHubExpectedObjectProvider> logger = logger;

    public async Task<Result<IReadOnlyCollection<ExpectedDatabaseObject>>> GetObjectsAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            logger.LogInformation("Retrieving expected objects from GitHub repository {Owner}/{Repository}", githubOptions.RepositoryOwner, githubOptions.RepositoryName);

            var client = BuildClient();
            var objects = new List<ExpectedDatabaseObject>();
            var errors = new List<IError>();

            var sqlEntries = await GetSqlFilesAsync(client, githubOptions.RootPath, cancellationToken).ConfigureAwait(false);

            foreach (var sqlEntry in sqlEntries)
            {
                if (!TryParseSqlPath(sqlEntry.Path, out var parsedPath))
                {
                    logger.LogDebug("Skipping SQL file with unsupported path structure {FilePath}", sqlEntry.Path);
                    continue;
                }

                if (!IsDatabaseIncluded(parsedPath.Database, githubOptions.Databases, githubOptions.DatabaseFilterMode)
                    || !IsIncluded(parsedPath.Schema, githubOptions.Schemas)
                    || !IsIncluded(parsedPath.ObjectType, githubOptions.ObjectTypes))
                    continue;

                var fileResult = await GetFileContentAsync(client, sqlEntry.Path, cancellationToken).ConfigureAwait(false);

                if (fileResult.IsFailed)
                {
                    logger.LogWarning("Failed to read SQL file {FilePath}: {Errors}", sqlEntry.Path, string.Join("; ", fileResult.Errors.Select(error => error.Message)));
                    errors.AddRange(fileResult.Errors);
                    continue;
                }

                var identifier = new DatabaseObjectIdentifier(parsedPath.ObjectType, parsedPath.Database, parsedPath.Schema, parsedPath.ObjectName, null);
                objects.Add(new ExpectedDatabaseObject(identifier, fileResult.Value.Content, sqlEntry.Path, fileResult.Value.Sha));
                logger.LogDebug("Added expected object {ObjectIdentifier} from {FilePath}", identifier, sqlEntry.Path);
            }

            if (errors.Count > 0 && objects.Count == 0)
            {
                logger.LogError("GitHub retrieval failed with {ErrorCount} error(s) and no objects discovered", errors.Count);
                return Result.Fail(errors);
            }

            Result<IReadOnlyCollection<ExpectedDatabaseObject>> result = objects;

            foreach (var error in errors)
                result.WithError(error);

            logger.LogInformation("GitHub retrieval complete. Discovered {ObjectCount} expected object(s) with {ErrorCount} non-fatal error(s)", objects.Count, errors.Count);
            return result;
        }
        catch (Exception exception)
        {
            return Result.Fail(new Error("Failed to retrieve expected objects from GitHub.").CausedBy(exception));
        }
    }

    private GitHubClient BuildClient()
    {
        var client = new GitHubClient(new ProductHeaderValue("DatabaseGuardian"));

        if (!string.IsNullOrWhiteSpace(githubOptions.PersonalAccessToken))
            client.Credentials = new Credentials(githubOptions.PersonalAccessToken);

        return client;
    }

    private async Task<IReadOnlyList<RepositoryContent>> GetContentsAsync(GitHubClient client, string? path, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var owner = githubOptions.RepositoryOwner;
        var repo = githubOptions.RepositoryName;
        var normalizedPath = string.IsNullOrWhiteSpace(path) ? "/" : path;

        return string.IsNullOrWhiteSpace(githubOptions.GitRef)
            ? await client.Repository.Content.GetAllContents(owner, repo, normalizedPath).ConfigureAwait(false)
            : await client.Repository.Content.GetAllContentsByRef(owner, repo, normalizedPath, githubOptions.GitRef).ConfigureAwait(false);
    }

    private async Task<IReadOnlyList<RepositoryContent>> GetSqlFilesAsync(GitHubClient client, string? rootPath, CancellationToken cancellationToken)
    {
        var foldersToProcess = new Queue<string?>();
        foldersToProcess.Enqueue(rootPath);

        var sqlFiles = new List<RepositoryContent>();

        while (foldersToProcess.Count > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var currentPath = foldersToProcess.Dequeue();
            var entries = await GetContentsAsync(client, currentPath, cancellationToken).ConfigureAwait(false);

            foreach (var entry in entries)
            {
                if (entry.Type == ContentType.Dir)
                {
                    foldersToProcess.Enqueue(entry.Path);
                    continue;
                }

                if (entry.Type == ContentType.File && entry.Name.EndsWith(".sql", StringComparison.OrdinalIgnoreCase))
                    sqlFiles.Add(entry);
            }
        }

        return sqlFiles;
    }

    private bool TryParseSqlPath(string fullPath, out (string Database, string Schema, DatabaseObjectType ObjectType, string ObjectName) parsedPath)
    {
        parsedPath = default;

        var rootPath = string.IsNullOrWhiteSpace(githubOptions.RootPath)
            ? string.Empty
            : githubOptions.RootPath.Trim('/');

        var normalizedPath = fullPath.Trim('/');

        if (!string.IsNullOrWhiteSpace(rootPath))
        {
            if (!normalizedPath.StartsWith(rootPath + "/", StringComparison.OrdinalIgnoreCase))
                return false;

            normalizedPath = normalizedPath[(rootPath.Length + 1)..];
        }

        var segments = normalizedPath.Split('/', StringSplitOptions.RemoveEmptyEntries);

        if (segments.Length < 4)
            return false;

        if (!FolderToObjectType.TryGetValue(segments[2], out var objectType))
            return false;

        var objectName = Path.GetFileNameWithoutExtension(segments[^1]);

        if (string.IsNullOrWhiteSpace(objectName))
            return false;

        parsedPath = (segments[0], segments[1], objectType, objectName);
        return true;
    }

    private async Task<Result<(string Content, string Sha)>> GetFileContentAsync(GitHubClient client, string path, CancellationToken cancellationToken)
    {
        try
        {
            cancellationToken.ThrowIfCancellationRequested();

            var contents = await GetContentsAsync(client, path, cancellationToken).ConfigureAwait(false);
            var file = contents.Count > 0 ? contents[0] : null;

            if (file is null)
                return Result.Fail($"No content returned for path '{path}'.");

            var decoded = string.Equals(file.Encoding, "base64", StringComparison.OrdinalIgnoreCase)
                ? System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(file.EncodedContent.Replace("\n", "")))
                : file.Content;

            return (decoded, file.Sha);
        }
        catch (Exception exception)
        {
            return Result.Fail(new Error($"Failed to read file '{path}' from GitHub.").CausedBy(exception));
        }
    }

    private static bool IsIncluded<T>(T value, IReadOnlyCollection<T> filter) =>
        filter.Count == 0 || filter.Contains(value);

    private static bool IsDatabaseIncluded(string value, IReadOnlyCollection<string> filter, DatabaseFilterMode filterMode) =>
        filter.Count == 0 || filterMode switch
        {
            DatabaseFilterMode.Include => filter.Contains(value, StringComparer.OrdinalIgnoreCase),
            DatabaseFilterMode.Exclude => !filter.Contains(value, StringComparer.OrdinalIgnoreCase),
            _ => filter.Contains(value, StringComparer.OrdinalIgnoreCase),
        };

    private static bool IsIncluded(string value, IReadOnlyCollection<string> filter) =>
        filter.Count == 0 || filter.Contains(value, StringComparer.OrdinalIgnoreCase);

    private static string PluralFolderName(DatabaseObjectType type) => type switch
    {
        DatabaseObjectType.Procedure => "Procedures",
        DatabaseObjectType.Function => "Functions",
        DatabaseObjectType.View => "Views",
        DatabaseObjectType.Table => "Tables",
        DatabaseObjectType.Task => "Tasks",
        DatabaseObjectType.Stream => "Streams",
        DatabaseObjectType.Sequence => "Sequences",
        DatabaseObjectType.Stage => "Stages",
        DatabaseObjectType.Pipe => "Pipes",
        _ => type.ToString() + "s",
    };
}
