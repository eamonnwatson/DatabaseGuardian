using DatabaseGuardian.Core.Comparison.Normalizers;
using Xunit;

namespace DatabaseGuardian.Core.Tests.Comparison.Normalizers;

public class IdentifierQuoteNormalizerTests
{
    // NormalizeQuotes

    [Fact]
    public void NormalizeQuotes_NullDefinition_ThrowsArgumentNullException()
    {
        var act = () => IdentifierQuoteNormalizer.NormalizeQuotes(null!);

        Assert.Throws<ArgumentNullException>(act);
    }

    [Fact]
    public void NormalizeQuotes_EmptyString_ReturnsEmpty()
    {
        var result = IdentifierQuoteNormalizer.NormalizeQuotes(string.Empty);

        Assert.Equal(string.Empty, result);
    }

    [Fact]
    public void NormalizeQuotes_NoQuotedIdentifiers_ReturnsUnchanged()
    {
        var result = IdentifierQuoteNormalizer.NormalizeQuotes("SELECT * FROM MY_TABLE");

        Assert.Equal("SELECT * FROM MY_TABLE", result);
    }

    [Fact]
    public void NormalizeQuotes_UnnecessaryQuotesOnSimpleUppercaseIdentifier_RemovesQuotes()
    {
        var result = IdentifierQuoteNormalizer.NormalizeQuotes("CREATE TABLE \"MY_TABLE\" (\"MY_COL\" NUMBER)");

        Assert.Equal("CREATE TABLE MY_TABLE (MY_COL NUMBER)", result);
    }

    [Fact]
    public void NormalizeQuotes_QuotesOnLowercaseIdentifier_PreservesQuotes()
    {
        var result = IdentifierQuoteNormalizer.NormalizeQuotes("CREATE TABLE \"myTable\" (id NUMBER)");

        Assert.Equal("CREATE TABLE \"myTable\" (id NUMBER)", result);
    }

    [Fact]
    public void NormalizeQuotes_QuotesOnIdentifierWithSpaces_PreservesQuotes()
    {
        var result = IdentifierQuoteNormalizer.NormalizeQuotes("CREATE TABLE \"MY TABLE\" (id NUMBER)");

        Assert.Equal("CREATE TABLE \"MY TABLE\" (id NUMBER)", result);
    }

    [Fact]
    public void NormalizeQuotes_QuotesOnReservedWord_PreservesQuotes()
    {
        var result = IdentifierQuoteNormalizer.NormalizeQuotes("CREATE TABLE \"SELECT\" (id NUMBER)");

        Assert.Equal("CREATE TABLE \"SELECT\" (id NUMBER)", result);
    }

    [Fact]
    public void NormalizeQuotes_QuotesOnIdentifierStartingWithDigit_PreservesQuotes()
    {
        var result = IdentifierQuoteNormalizer.NormalizeQuotes("CREATE TABLE \"1TABLE\" (id NUMBER)");

        Assert.Equal("CREATE TABLE \"1TABLE\" (id NUMBER)", result);
    }

    [Fact]
    public void NormalizeQuotes_QuotesOnIdentifierWithSpecialChar_PreservesQuotes()
    {
        var result = IdentifierQuoteNormalizer.NormalizeQuotes("SELECT \"MY-COL\" FROM T");

        Assert.Equal("SELECT \"MY-COL\" FROM T", result);
    }

    [Fact]
    public void NormalizeQuotes_MixedQuotedIdentifiers_RemovesUnnecessaryKeepsNecessary()
    {
        var result = IdentifierQuoteNormalizer.NormalizeQuotes("SELECT \"GOOD_COL\", \"bad_col\" FROM \"MY_TABLE\"");

        Assert.Equal("SELECT GOOD_COL, \"bad_col\" FROM MY_TABLE", result);
    }

    [Fact]
    public void NormalizeQuotes_IdentifierWithUnderscoreAndDigits_RemovesUnnecessaryQuotes()
    {
        var result = IdentifierQuoteNormalizer.NormalizeQuotes("SELECT \"COL_1\" FROM T");

        Assert.Equal("SELECT COL_1 FROM T", result);
    }
}
