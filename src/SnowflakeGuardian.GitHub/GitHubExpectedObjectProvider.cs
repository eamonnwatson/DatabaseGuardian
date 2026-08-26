using FluentResults;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Octokit;
using SnowflakeGuardian.Core.Enums;
using SnowflakeGuardian.Core.Interfaces;
using SnowflakeGuardian.Core.Models;
using SnowflakeGuardian.GitHub.Options;
using System.Collections.ObjectModel;

namespace SnowflakeGuardian.GitHub;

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

            var databaseEntries = await GetContentsAsync(client, githubOptions.RootPath, cancellationToken).ConfigureAwait(false);
            logger.LogDebug("Discovered {DatabaseEntryCount} root entries at path {RootPath}", databaseEntries.Count, string.IsNullOrWhiteSpace(githubOptions.RootPath) ? "/" : githubOptions.RootPath);

            foreach (var dbEntry in databaseEntries.Where(e => e.Type == ContentType.Dir))
            {
                if (!IsIncluded(dbEntry.Name, githubOptions.Databases))
                    continue;

                logger.LogDebug("Processing database folder {DatabaseFolder}", dbEntry.Path);
                var schemaEntries = await GetContentsAsync(client, dbEntry.Path, cancellationToken).ConfigureAwait(false);

                foreach (var schemaEntry in schemaEntries.Where(e => e.Type == ContentType.Dir))
                {
                    if (!IsIncluded(schemaEntry.Name, githubOptions.Schemas))
                        continue;

                    logger.LogDebug("Processing schema folder {SchemaFolder}", schemaEntry.Path);
                    var objectTypeEntries = await GetContentsAsync(client, schemaEntry.Path, cancellationToken).ConfigureAwait(false);

                    foreach (var objectTypeEntry in objectTypeEntries.Where(e => e.Type == ContentType.Dir))
                    {
                        if (!FolderToObjectType.TryGetValue(objectTypeEntry.Name, out var objectType))
                            continue;

                        if (!IsIncluded(objectType, githubOptions.ObjectTypes))
                            continue;

                        logger.LogDebug("Processing object type folder {ObjectTypeFolder}", objectTypeEntry.Path);
                        var fileEntries = await GetContentsAsync(client, objectTypeEntry.Path, cancellationToken).ConfigureAwait(false);

                        foreach (var fileEntry in fileEntries.Where(e => e.Type == ContentType.File && e.Name.EndsWith(".sql", StringComparison.OrdinalIgnoreCase)))
                        {
                            var fileResult = await GetFileContentAsync(client, fileEntry.Path, cancellationToken).ConfigureAwait(false);

                            if (fileResult.IsFailed)
                            {
                                logger.LogWarning("Failed to read SQL file {FilePath}: {Errors}", fileEntry.Path, string.Join("; ", fileResult.Errors.Select(error => error.Message)));
                                errors.AddRange(fileResult.Errors);
                                continue;
                            }

                            var objectName = Path.GetFileNameWithoutExtension(fileEntry.Name);
                            var identifier = new DatabaseObjectIdentifier(objectType, dbEntry.Name, schemaEntry.Name, objectName, null);
                            objects.Add(new ExpectedDatabaseObject(identifier, fileResult.Value.Content, fileEntry.Path, fileResult.Value.Sha));
                            logger.LogDebug("Added expected object {ObjectIdentifier} from {FilePath}", identifier, fileEntry.Path);
                        }
                    }
                }
            }

            if (errors.Count > 0 && objects.Count == 0)
            {
                logger.LogError("GitHub retrieval failed with {ErrorCount} error(s) and no objects discovered", errors.Count);
                return Result.Fail<IReadOnlyCollection<ExpectedDatabaseObject>>(errors);
            }

            var result = Result.Ok<IReadOnlyCollection<ExpectedDatabaseObject>>(objects);

            foreach (var error in errors)
                result.WithError(error);

            logger.LogInformation("GitHub retrieval complete. Discovered {ObjectCount} expected object(s) with {ErrorCount} non-fatal error(s)", objects.Count, errors.Count);
            return result;
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Failed to retrieve expected objects from GitHub");
            return Result.Fail<IReadOnlyCollection<ExpectedDatabaseObject>>(
                new Error("Failed to retrieve expected objects from GitHub.").CausedBy(exception));
        }
    }

    private GitHubClient BuildClient()
    {
        logger.LogDebug("Creating GitHub client");
        var client = new GitHubClient(new ProductHeaderValue("SnowflakeGuardian"));

        if (!string.IsNullOrWhiteSpace(githubOptions.PersonalAccessToken))
        {
            logger.LogDebug("Configuring GitHub client credentials");
            client.Credentials = new Credentials(githubOptions.PersonalAccessToken);
        }

        return client;
    }

    private async Task<IReadOnlyList<RepositoryContent>> GetContentsAsync(GitHubClient client, string? path, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var owner = githubOptions.RepositoryOwner;
        var repo = githubOptions.RepositoryName;
        var normalizedPath = string.IsNullOrWhiteSpace(path) ? "/" : path;

        logger.LogDebug("Requesting GitHub contents for path {Path} (ref: {GitRef})", normalizedPath, githubOptions.GitRef ?? "default");
        return string.IsNullOrWhiteSpace(githubOptions.GitRef)
            ? await client.Repository.Content.GetAllContents(owner, repo, normalizedPath).ConfigureAwait(false)
            : await client.Repository.Content.GetAllContentsByRef(owner, repo, normalizedPath, githubOptions.GitRef).ConfigureAwait(false);
    }

    private async Task<Result<(string Content, string Sha)>> GetFileContentAsync(GitHubClient client, string path, CancellationToken cancellationToken)
    {
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            logger.LogDebug("Reading GitHub file content for {Path}", path);

            var contents = await GetContentsAsync(client, path, cancellationToken).ConfigureAwait(false);
            var file = contents.Count > 0 ? contents[0] : null;

            if (file is null)
                return Result.Fail<(string, string)>($"No content returned for path '{path}'.");

            var decoded = string.Equals(file.Encoding, "base64", StringComparison.OrdinalIgnoreCase)
                ? System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(file.EncodedContent.Replace("\n", "")))
                : file.Content;

            return Result.Ok((decoded, file.Sha));
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Failed to read GitHub file {Path}", path);
            return Result.Fail<(string, string)>(
                new Error($"Failed to read file '{path}' from GitHub.").CausedBy(exception));
        }
    }

    private static bool IsIncluded<T>(T value, IReadOnlyCollection<T> filter) =>
        filter.Count == 0 || filter.Contains(value);

    private static bool IsIncluded(string value, IReadOnlyCollection<string> filter) =>
        filter.Count == 0 || filter.Contains(value, StringComparer.OrdinalIgnoreCase);

    private static string PluralFolderName(DatabaseObjectType type) => type switch
    {
        DatabaseObjectType.Procedure => "Procedures",
        DatabaseObjectType.Function  => "Functions",
        DatabaseObjectType.View      => "Views",
        DatabaseObjectType.Table     => "Tables",
        DatabaseObjectType.Task      => "Tasks",
        DatabaseObjectType.Stream    => "Streams",
        DatabaseObjectType.Sequence  => "Sequences",
        DatabaseObjectType.Stage     => "Stages",
        DatabaseObjectType.Pipe      => "Pipes",
        _                            => type.ToString() + "s",
    };
}
