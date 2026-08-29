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
}
