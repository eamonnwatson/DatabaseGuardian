namespace DatabaseGuardian.Core.Models;

public enum DiffChangeType
{
    Unchanged,
    Inserted,
    Deleted,
    Modified,
    Imaginary
}

public sealed record DefinitionDiffPiece(string? Text, DiffChangeType Type, int? Position, IReadOnlyList<DefinitionDiffPiece> SubPieces);

public sealed record DefinitionDiff(IReadOnlyList<DefinitionDiffPiece> OldLines, IReadOnlyList<DefinitionDiffPiece> NewLines);
