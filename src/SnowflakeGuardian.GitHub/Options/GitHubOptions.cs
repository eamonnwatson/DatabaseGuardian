using SnowflakeGuardian.Core.Enums;

namespace SnowflakeGuardian.GitHub.Options;

/// <summary>
/// Configuration for retrieving expected database objects from a GitHub repository.
/// </summary>
/// <remarks>
/// The repository must follow the folder convention:
///   {RootPath}/{Database}/{Schema}/{ObjectType}/{Name}.sql
/// where ObjectType is the plural form of <see cref="DatabaseObjectType"/> (e.g. Procedures, Tables, Views).
/// </remarks>
public sealed record GitHubOptions
{
    /// <summary>GitHub personal access token. If null, unauthenticated requests are made (rate-limited).</summary>
    public string? PersonalAccessToken { get; set; }

    /// <summary>Repository owner (user or organisation).</summary>
    public required string RepositoryOwner { get; set; }

    /// <summary>Repository name.</summary>
    public required string RepositoryName { get; set; }

    /// <summary>Branch, tag, or commit SHA to read from. Defaults to the repository default branch when null.</summary>
    public string? GitRef { get; set; }

    /// <summary>
    /// Root path inside the repository under which the Database/Schema/ObjectType folder tree lives.
    /// Leave null or empty to use the repository root.
    /// </summary>
    public string? RootPath { get; set; }

    /// <summary>
    /// Restrict scanning to these database names. When empty, all databases are included.
    /// </summary>
    public IReadOnlyCollection<string> Databases { get; set; } = [];

    /// <summary>
    /// Restrict scanning to these schema names. When empty, all schemas are included.
    /// </summary>
    public IReadOnlyCollection<string> Schemas { get; set; } = [];

    /// <summary>
    /// Restrict scanning to these object types. When empty, all object types are included.
    /// </summary>
    public IReadOnlyCollection<DatabaseObjectType> ObjectTypes { get; set; } = [];
}
