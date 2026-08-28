namespace DatabaseGuardian.Core.Enums;

/// <summary>
/// Controls how the <c>Databases</c> list is applied when scanning.
/// </summary>
public enum DatabaseFilterMode
{
    /// <summary>Scan only the databases listed in <c>Databases</c>. When <c>Databases</c> is empty, all databases are included.</summary>
    Include,

    /// <summary>Scan all databases <em>except</em> those listed in <c>Databases</c>. When <c>Databases</c> is empty, all databases are included.</summary>
    Exclude,
}
