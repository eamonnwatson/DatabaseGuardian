using DatabaseGuardian.Core.Enums;

namespace DatabaseGuardian.GitHub.Options;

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
    /// Controls how <see cref="Databases"/> is applied.
    /// <list type="bullet">
    ///   <item><term><see cref="DatabaseFilterMode.Include"/></term><description>Scan only the listed databases (default).</description></item>
    ///   <item><term><see cref="DatabaseFilterMode.Exclude"/></term><description>Scan all databases except the listed ones.</description></item>
    /// </list>
    /// When <see cref="Databases"/> is empty this property has no effect and all databases are scanned.
    /// </summary>
    public DatabaseFilterMode DatabaseFilterMode { get; set; } = DatabaseFilterMode.Include;

    /// <summary>
    /// Database names used with <see cref="DatabaseFilterMode"/> to include or exclude specific databases.
    /// When empty, all databases are scanned regardless of <see cref="DatabaseFilterMode"/>.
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
