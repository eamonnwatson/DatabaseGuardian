using DatabaseGuardian.Core.Comparison;
using DatabaseGuardian.Core.Models;
using Xunit;

namespace DatabaseGuardian.Core.Tests.Comparison;

public class TextDefinitionDifferTests
{
    private readonly TextDefinitionDiffer differ = new();

    [Fact]
    public void CreateDiff_DifferentDefinitions_ReturnsDiffModelWithLines()
    {
        // Arrange
        const string expected = "SELECT 1;";
        const string actual = "SELECT 2;";

        // Act
        var result = differ.CreateDiff(expected, actual);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.NotEmpty(result.Value.OldLines);
        Assert.NotEmpty(result.Value.NewLines);
    }

    [Fact]
    public void CreateDiff_ModifiedToken_HighlightsWordLevelChanges()
    {
        // Arrange
        const string expected = "SELECT OLD_VALUE FROM T;";
        const string actual = "SELECT NEW_VALUE FROM T;";

        // Act
        var result = differ.CreateDiff(expected, actual);

        // Assert
        Assert.True(result.IsSuccess);
        var modifiedOldLine = result.Value.OldLines.FirstOrDefault(l => l.Type is DiffChangeType.Modified);
        var modifiedNewLine = result.Value.NewLines.FirstOrDefault(l => l.Type is DiffChangeType.Modified);

        Assert.NotNull(modifiedOldLine);
        Assert.NotNull(modifiedNewLine);
        Assert.Contains(modifiedOldLine.SubPieces, p => p.Type is DiffChangeType.Deleted);
        Assert.Contains(modifiedNewLine.SubPieces, p => p.Type is DiffChangeType.Inserted);
    }

    [Fact]
    public void CreateDiff_EmptyDefinitions_ReturnsEmptyDiffModel()
    {
        // Arrange
        const string expected = "";
        const string actual = "";

        // Act
        var result = differ.CreateDiff(expected, actual);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value.OldLines);
        Assert.Empty(result.Value.NewLines);
    }
}
