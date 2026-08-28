using DatabaseGuardian.Core.Comparison.Normalizers;
using Xunit;

namespace DatabaseGuardian.Core.Tests.Comparison.Normalizers;

public class ProcedureFunctionBodyExtractorTests
{
    // HasBodyWrapper tests

    [Fact]
    public void HasBodyWrapper_NullDefinition_ThrowsArgumentNullException()
    {
        // Act & Assert
        Assert.Throws<ArgumentNullException>(() => ProcedureFunctionBodyExtractor.HasBodyWrapper(null!));
    }

    [Fact]
    public void HasBodyWrapper_DefinitionWithAsWrapper_ReturnsTrue()
    {
        // Arrange
        var definition = "CREATE PROCEDURE foo() AS 'BEGIN RETURN 1; END'";

        // Act
        var result = ProcedureFunctionBodyExtractor.HasBodyWrapper(definition);

        // Assert
        Assert.True(result);
    }

    [Fact]
    public void HasBodyWrapper_DefinitionWithoutAsWrapper_ReturnsFalse()
    {
        // Arrange
        var definition = "CREATE TABLE foo (id INT)";

        // Act
        var result = ProcedureFunctionBodyExtractor.HasBodyWrapper(definition);

        // Assert
        Assert.False(result);
    }

    [Fact]
    public void HasBodyWrapper_EmptyString_ReturnsFalse()
    {
        // Act
        var result = ProcedureFunctionBodyExtractor.HasBodyWrapper(string.Empty);

        // Assert
        Assert.False(result);
    }

    [Fact]
    public void HasBodyWrapper_CaseInsensitiveAs_ReturnsTrue()
    {
        // Arrange
        var definition = "CREATE PROCEDURE foo() as 'BEGIN END'";

        // Act
        var result = ProcedureFunctionBodyExtractor.HasBodyWrapper(definition);

        // Assert
        Assert.True(result);
    }

    [Fact]
    public void HasBodyWrapper_MultilineBody_ReturnsTrue()
    {
        // Arrange
        var definition = "CREATE PROCEDURE foo()\nAS '\nDECLARE\n  x INT;\nBEGIN\n  RETURN x;\nEND\n'";

        // Act
        var result = ProcedureFunctionBodyExtractor.HasBodyWrapper(definition);

        // Assert
        Assert.True(result);
    }

    // ExtractAndUnescapeBody tests

    [Fact]
    public void ExtractAndUnescapeBody_NullDefinition_ThrowsArgumentNullException()
    {
        // Act & Assert
        Assert.Throws<ArgumentNullException>(() => ProcedureFunctionBodyExtractor.ExtractAndUnescapeBody(null!));
    }

    [Fact]
    public void ExtractAndUnescapeBody_NoWrapper_ReturnsOriginal()
    {
        // Arrange
        var definition = "CREATE TABLE foo (id INT)";

        // Act
        var result = ProcedureFunctionBodyExtractor.ExtractAndUnescapeBody(definition);

        // Assert
        Assert.Equal(definition, result);
    }

    [Fact]
    public void ExtractAndUnescapeBody_WithWrapper_ReturnsUnwrappedBody()
    {
        // Arrange
        var definition = "CREATE PROCEDURE foo() AS 'BEGIN RETURN 1; END'";

        // Act
        var result = ProcedureFunctionBodyExtractor.ExtractAndUnescapeBody(definition);

        // Assert
        Assert.Contains("AS\n", result);
        Assert.Contains("BEGIN RETURN 1; END", result);
        Assert.StartsWith("CREATE PROCEDURE foo() ", result);
    }

    [Fact]
    public void ExtractAndUnescapeBody_WithEscapedQuotes_UnescapesQuotes()
    {
        // Arrange
        var definition = "CREATE PROCEDURE foo() AS 'RETURN ''hello'';'";

        // Act
        var result = ProcedureFunctionBodyExtractor.ExtractAndUnescapeBody(definition);

        // Assert
        Assert.Contains("RETURN 'hello';", result);
    }

    [Fact]
    public void ExtractAndUnescapeBody_WithSignatureBeforeAs_PreservesSignature()
    {
        // Arrange
        var definition = "CREATE FUNCTION bar(x INT)\nRETURNS INT\nAS 'BEGIN RETURN x; END'";

        // Act
        var result = ProcedureFunctionBodyExtractor.ExtractAndUnescapeBody(definition);

        // Assert
        Assert.StartsWith("CREATE FUNCTION bar(x INT)\nRETURNS INT\n", result);
        Assert.Contains("AS\n", result);
        Assert.Contains("BEGIN RETURN x; END", result);
    }

    [Fact]
    public void ExtractAndUnescapeBody_EmptyString_ReturnsEmptyString()
    {
        // Act
        var result = ProcedureFunctionBodyExtractor.ExtractAndUnescapeBody(string.Empty);

        // Assert
        Assert.Equal(string.Empty, result);
    }

    [Fact]
    public void ExtractAndUnescapeBody_MultilineBody_ExtractsCorrectly()
    {
        // Arrange
        var definition = "CREATE PROCEDURE foo() AS '\nDECLARE\n  x INT := 1;\nBEGIN\n  RETURN x;\nEND\n'";

        // Act
        var result = ProcedureFunctionBodyExtractor.ExtractAndUnescapeBody(definition);

        // Assert
        Assert.Contains("AS\n", result);
        Assert.Contains("DECLARE", result);
        Assert.Contains("RETURN x;", result);
    }

    [Fact]
    public void ExtractAndUnescapeBody_BodyWithNoEscapedQuotes_BodyUnchanged()
    {
        // Arrange
        var definition = "CREATE PROCEDURE foo() AS 'BEGIN END'";

        // Act
        var result = ProcedureFunctionBodyExtractor.ExtractAndUnescapeBody(definition);

        // Assert
        Assert.Equal("CREATE PROCEDURE foo() AS\nBEGIN END", result);
    }

    // ShouldExtractBody tests

    [Fact]
    public void ShouldExtractBody_NullDefinition_ThrowsArgumentNullException()
    {
        // Act & Assert
        Assert.Throws<ArgumentNullException>(() => ProcedureFunctionBodyExtractor.ShouldExtractBody(null!));
    }

    [Fact]
    public void ShouldExtractBody_WithAsSingleQuoteAndDeclare_ReturnsTrue()
    {
        // Arrange
        var definition = "CREATE PROCEDURE foo() AS 'DECLARE x INT;'";

        // Act
        var result = ProcedureFunctionBodyExtractor.ShouldExtractBody(definition);

        // Assert
        Assert.True(result);
    }

    [Fact]
    public void ShouldExtractBody_WithAsSingleQuoteAndBegin_ReturnsTrue()
    {
        // Arrange
        var definition = "CREATE PROCEDURE foo() AS 'BEGIN RETURN 1; END'";

        // Act
        var result = ProcedureFunctionBodyExtractor.ShouldExtractBody(definition);

        // Assert
        Assert.True(result);
    }

    [Fact]
    public void ShouldExtractBody_WithAsSingleQuoteAndReturn_ReturnsTrue()
    {
        // Arrange
        var definition = "CREATE FUNCTION foo() AS 'RETURN 42'";

        // Act
        var result = ProcedureFunctionBodyExtractor.ShouldExtractBody(definition);

        // Assert
        Assert.True(result);
    }

    [Fact]
    public void ShouldExtractBody_WithAsSingleQuoteAndDollarSigns_ReturnsTrue()
    {
        // Arrange
        var definition = "CREATE FUNCTION foo() AS '$$some body$$'";

        // Act
        var result = ProcedureFunctionBodyExtractor.ShouldExtractBody(definition);

        // Assert
        Assert.True(result);
    }

    [Fact]
    public void ShouldExtractBody_NoAsSingleQuote_ReturnsFalse()
    {
        // Arrange
        var definition = "CREATE TABLE foo (id INT)";

        // Act
        var result = ProcedureFunctionBodyExtractor.ShouldExtractBody(definition);

        // Assert
        Assert.False(result);
    }

    [Fact]
    public void ShouldExtractBody_HasAsSingleQuoteButNoBodyIndicators_ReturnsFalse()
    {
        // Arrange
        var definition = "CREATE PROCEDURE foo() AS 'SELECT 1'";

        // Act
        var result = ProcedureFunctionBodyExtractor.ShouldExtractBody(definition);

        // Assert
        Assert.False(result);
    }

    [Fact]
    public void ShouldExtractBody_EmptyString_ReturnsFalse()
    {
        // Act
        var result = ProcedureFunctionBodyExtractor.ShouldExtractBody(string.Empty);

        // Assert
        Assert.False(result);
    }

    [Fact]
    public void ShouldExtractBody_CaseInsensitive_ReturnsTrue()
    {
        // Arrange
        var definition = "create procedure foo() as 'begin return 1; end'";

        // Act
        var result = ProcedureFunctionBodyExtractor.ShouldExtractBody(definition);

        // Assert
        Assert.True(result);
    }
}
