using DatabaseGuardian.Core.Comparison.Parsing;
using Xunit;

namespace DatabaseGuardian.Core.Tests.Comparison.Parsing;

public class CanonicalSqlGeneratorTests
{
    // Generate tests

    [Fact]
    public void Generate_NullComponents_ReturnsFailure()
    {
        var result = CanonicalSqlGenerator.Generate(null!);

        Assert.True(result.IsFailed);
        Assert.Contains(result.Errors, e => e.Message.Contains("null"));
    }

    [Fact]
    public void Generate_InvalidComponents_ReturnsFailure()
    {
        var components = new SqlComponents { IsValid = false, NormalizedSql = "SELECT 1" };

        var result = CanonicalSqlGenerator.Generate(components);

        Assert.True(result.IsFailed);
        Assert.Contains(result.Errors, e => e.Message.Contains("invalid"));
    }

    [Fact]
    public void Generate_ValidComponents_ReturnsCanonicalSql()
    {
        var components = new SqlComponents { IsValid = true, NormalizedSql = "SELECT 1" };

        var result = CanonicalSqlGenerator.Generate(components);

        Assert.True(result.IsSuccess);
        Assert.False(string.IsNullOrWhiteSpace(result.Value));
    }

    [Fact]
    public void Generate_ValidComponents_EnsuresTrailingNewline()
    {
        var components = new SqlComponents { IsValid = true, NormalizedSql = "SELECT 1" };

        var result = CanonicalSqlGenerator.Generate(components);

        Assert.True(result.IsSuccess);
        Assert.EndsWith("\n", result.Value);
    }

    [Fact]
    public void Generate_ValidComponentsWithTrailingWhitespace_TrimsAndAddsNewline()
    {
        var components = new SqlComponents { IsValid = true, NormalizedSql = "  SELECT 1  " };

        var result = CanonicalSqlGenerator.Generate(components);

        Assert.True(result.IsSuccess);
        Assert.StartsWith("SELECT 1", result.Value);
        Assert.EndsWith("\n", result.Value);
    }

    [Fact]
    public void Generate_ValidComponentsAlreadyHasTrailingNewline_DoesNotDuplicate()
    {
        var components = new SqlComponents { IsValid = true, NormalizedSql = "SELECT 1\n" };

        var result = CanonicalSqlGenerator.Generate(components);

        Assert.True(result.IsSuccess);
        Assert.Equal("SELECT 1\n", result.Value);
    }

    [Fact]
    public void Generate_ValidComponentsWithEmptyNormalizedSql_ReturnsEmptyString()
    {
        var components = new SqlComponents { IsValid = true, NormalizedSql = "" };

        var result = CanonicalSqlGenerator.Generate(components);

        Assert.True(result.IsSuccess);
        Assert.Equal(string.Empty, result.Value);
    }

    [Fact]
    public void Generate_ValidComponentsWithWhitespaceNormalizedSql_ReturnsEmptyString()
    {
        var components = new SqlComponents { IsValid = true, NormalizedSql = "   " };

        var result = CanonicalSqlGenerator.Generate(components);

        Assert.True(result.IsSuccess);
        Assert.Equal(string.Empty, result.Value);
    }

    // IsValidCanonical tests

    [Fact]
    public void IsValidCanonical_NullInput_ReturnsFalse()
    {
        var result = CanonicalSqlGenerator.IsValidCanonical(null!);

        Assert.False(result);
    }

    [Fact]
    public void IsValidCanonical_EmptyString_ReturnsFalse()
    {
        var result = CanonicalSqlGenerator.IsValidCanonical(string.Empty);

        Assert.False(result);
    }

    [Fact]
    public void IsValidCanonical_WhitespaceOnly_ReturnsFalse()
    {
        var result = CanonicalSqlGenerator.IsValidCanonical("   ");

        Assert.False(result);
    }

    [Fact]
    public void IsValidCanonical_ValidSql_ReturnsTrue()
    {
        var result = CanonicalSqlGenerator.IsValidCanonical("SELECT 1");

        Assert.True(result);
    }

    [Fact]
    public void IsValidCanonical_SqlWithLeadingAndTrailingSpaces_ReturnsTrue()
    {
        var result = CanonicalSqlGenerator.IsValidCanonical("  SELECT 1  ");

        Assert.True(result);
    }

    // AreEquivalent tests

    [Fact]
    public void AreEquivalent_NullFirstArg_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => CanonicalSqlGenerator.AreEquivalent(null!, "SELECT 1"));
    }

    [Fact]
    public void AreEquivalent_NullSecondArg_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => CanonicalSqlGenerator.AreEquivalent("SELECT 1", null!));
    }

    [Fact]
    public void AreEquivalent_IdenticalStrings_ReturnsTrue()
    {
        var result = CanonicalSqlGenerator.AreEquivalent("SELECT 1\n", "SELECT 1\n");

        Assert.True(result);
    }

    [Fact]
    public void AreEquivalent_DifferentStrings_ReturnsFalse()
    {
        var result = CanonicalSqlGenerator.AreEquivalent("SELECT 1\n", "SELECT 2\n");

        Assert.False(result);
    }

    [Fact]
    public void AreEquivalent_CaseDifferentStrings_ReturnsFalse()
    {
        var result = CanonicalSqlGenerator.AreEquivalent("select 1\n", "SELECT 1\n");

        Assert.False(result);
    }

    [Fact]
    public void AreEquivalent_BothEmpty_ReturnsTrue()
    {
        var result = CanonicalSqlGenerator.AreEquivalent(string.Empty, string.Empty);

        Assert.True(result);
    }
}
