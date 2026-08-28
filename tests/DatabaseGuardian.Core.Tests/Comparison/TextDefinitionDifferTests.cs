using DatabaseGuardian.Core.Comparison;
using Xunit;

namespace DatabaseGuardian.Core.Tests.Comparison;

public class TextDefinitionDifferTests
{
    private readonly TextDefinitionDiffer differ = new();

    [Fact]
    public void CreateDiff_DifferentDefinitions_ReturnsSideBySideHtmlTable()
    {
        // Arrange
        const string expected = "SELECT 1;";
        const string actual = "SELECT 2;";

        // Act
        var diff = differ.CreateDiff(expected, actual);

        // Assert
        Assert.Contains("<table role='presentation'", diff, StringComparison.Ordinal);
        Assert.Contains(">Expected<", diff, StringComparison.Ordinal);
        Assert.Contains(">Actual<", diff, StringComparison.Ordinal);
        Assert.Contains("SELECT", diff, StringComparison.Ordinal);
    }

    [Fact]
    public void CreateDiff_ModifiedToken_HighlightsWordLevelChanges()
    {
        // Arrange
        const string expected = "SELECT OLD_VALUE FROM T;";
        const string actual = "SELECT NEW_VALUE FROM T;";

        // Act
        var diff = differ.CreateDiff(expected, actual);

        // Assert
        Assert.Contains("background:#fecaca", diff, StringComparison.Ordinal);
        Assert.Contains("background:#bbf7d0", diff, StringComparison.Ordinal);
    }

    [Fact]
    public void CreateDiff_EmptyDefinitions_ReturnsNoDifferencesMessage()
    {
        // Arrange
        const string expected = "";
        const string actual = "";

        // Act
        var diff = differ.CreateDiff(expected, actual);

        // Assert
        Assert.Contains("No differences.", diff, StringComparison.Ordinal);
    }
}
