using DatabaseGuardian.Core.Interfaces;
using DatabaseGuardian.Core.Models;
using DiffPlex;
using DiffPlex.DiffBuilder;
using DiffPlex.DiffBuilder.Model;
using FluentResults;

namespace DatabaseGuardian.Core.Comparison;

internal sealed class TextDefinitionDiffer : IDefinitionDiffer
{
    private static readonly SideBySideDiffBuilder SideBySideBuilder = new(new Differ());

    public Result<DefinitionDiff> CreateDiff(string expectedDefinition, string actualDefinition)
    {
        if (expectedDefinition is null)
            return Result.Fail("Expected definition cannot be null.");

        if (actualDefinition is null)
            return Result.Fail("Actual definition cannot be null.");

        try
        {
            var model = SideBySideBuilder.BuildDiffModel(expectedDefinition, actualDefinition);
            return Result.Ok(MapToDefinitionDiff(model));
        }
        catch (Exception ex)
        {
            return Result.Fail(new ExceptionalError("Failed to compute definition diff.", ex));
        }
    }

    private static DefinitionDiff MapToDefinitionDiff(SideBySideDiffModel model) => new(MapLines(model.OldText.Lines), MapLines(model.NewText.Lines));

    private static IReadOnlyList<DefinitionDiffPiece> MapLines(IList<DiffPiece> lines) => [.. lines.Select(MapPiece)];

    private static DefinitionDiffPiece MapPiece(DiffPiece piece) => new(piece.Text, MapChangeType(piece.Type), piece.Position, [.. piece.SubPieces.Select(MapPiece)]);

    private static DiffChangeType MapChangeType(ChangeType changeType) =>
        changeType switch
        {
            ChangeType.Inserted => DiffChangeType.Inserted,
            ChangeType.Deleted => DiffChangeType.Deleted,
            ChangeType.Modified => DiffChangeType.Modified,
            ChangeType.Imaginary => DiffChangeType.Imaginary,
            _ => DiffChangeType.Unchanged
        };
}

