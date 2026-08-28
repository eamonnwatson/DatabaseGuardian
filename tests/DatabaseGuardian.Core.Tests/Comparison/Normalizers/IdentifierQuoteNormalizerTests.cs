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

    // ShouldBeQuoted

    [Fact]
    public void ShouldBeQuoted_NullIdentifier_ThrowsArgumentNullException()
    {
        var act = () => { IdentifierQuoteNormalizer.ShouldBeQuoted(null!); };

        Assert.Throws<ArgumentNullException>(act);
    }

    [Fact]
    public void ShouldBeQuoted_SimpleUppercaseIdentifier_ReturnsFalse()
    {
        var result = IdentifierQuoteNormalizer.ShouldBeQuoted("MY_TABLE");

        Assert.False(result);
    }

    [Fact]
    public void ShouldBeQuoted_LowercaseIdentifier_ReturnsTrue()
    {
        var result = IdentifierQuoteNormalizer.ShouldBeQuoted("myTable");

        Assert.True(result);
    }

    [Fact]
    public void ShouldBeQuoted_ReservedWord_ReturnsTrue()
    {
        var result = IdentifierQuoteNormalizer.ShouldBeQuoted("SELECT");

        Assert.True(result);
    }

    [Fact]
    public void ShouldBeQuoted_ReservedWordLowercase_ReturnsTrue()
    {
        var result = IdentifierQuoteNormalizer.ShouldBeQuoted("select");

        Assert.True(result);
    }

    [Fact]
    public void ShouldBeQuoted_IdentifierStartingWithDigit_ReturnsTrue()
    {
        var result = IdentifierQuoteNormalizer.ShouldBeQuoted("1COL");

        Assert.True(result);
    }

    [Fact]
    public void ShouldBeQuoted_IdentifierWithSpaces_ReturnsTrue()
    {
        var result = IdentifierQuoteNormalizer.ShouldBeQuoted("MY COL");

        Assert.True(result);
    }

    [Fact]
    public void ShouldBeQuoted_IdentifierWithSpecialChar_ReturnsTrue()
    {
        var result = IdentifierQuoteNormalizer.ShouldBeQuoted("MY-COL");

        Assert.True(result);
    }

    [Fact]
    public void ShouldBeQuoted_WhitespaceIdentifier_ReturnsTrue()
    {
        var result = IdentifierQuoteNormalizer.ShouldBeQuoted("   ");

        Assert.True(result);
    }

    [Fact]
    public void ShouldBeQuoted_EmptyIdentifier_ReturnsTrue()
    {
        var result = IdentifierQuoteNormalizer.ShouldBeQuoted(string.Empty);

        Assert.True(result);
    }

    [Fact]
    public void ShouldBeQuoted_UppercaseWithUnderscoreAndDigits_ReturnsFalse()
    {
        var result = IdentifierQuoteNormalizer.ShouldBeQuoted("MY_TABLE_1");

        Assert.False(result);
    }

    [Fact]
    public void ShouldBeQuoted_LeadingUnderscore_ReturnsFalse()
    {
        var result = IdentifierQuoteNormalizer.ShouldBeQuoted("_MY_TABLE");

        Assert.False(result);
    }

    // QuoteIfNecessary

    [Fact]
    public void QuoteIfNecessary_NullIdentifier_ThrowsArgumentNullException()
    {
        var act = () => IdentifierQuoteNormalizer.QuoteIfNecessary(null!);

        Assert.Throws<ArgumentNullException>(act);
    }

    [Fact]
    public void QuoteIfNecessary_SimpleUppercaseIdentifier_ReturnsUnquoted()
    {
        var result = IdentifierQuoteNormalizer.QuoteIfNecessary("MY_TABLE");

        Assert.Equal("MY_TABLE", result);
    }

    [Fact]
    public void QuoteIfNecessary_LowercaseIdentifier_ReturnsQuoted()
    {
        var result = IdentifierQuoteNormalizer.QuoteIfNecessary("myTable");

        Assert.Equal("\"myTable\"", result);
    }

    [Fact]
    public void QuoteIfNecessary_ReservedWord_ReturnsQuoted()
    {
        var result = IdentifierQuoteNormalizer.QuoteIfNecessary("SELECT");

        Assert.Equal("\"SELECT\"", result);
    }

    [Fact]
    public void QuoteIfNecessary_IdentifierWithSpaces_ReturnsQuoted()
    {
        var result = IdentifierQuoteNormalizer.QuoteIfNecessary("MY COL");

        Assert.Equal("\"MY COL\"", result);
    }

    [Fact]
    public void QuoteIfNecessary_IdentifierStartingWithDigit_ReturnsQuoted()
    {
        var result = IdentifierQuoteNormalizer.QuoteIfNecessary("1COL");

        Assert.Equal("\"1COL\"", result);
    }

    [Fact]
    public void QuoteIfNecessary_UppercaseWithUnderscoreAndDigits_ReturnsUnquoted()
    {
        var result = IdentifierQuoteNormalizer.QuoteIfNecessary("COL_1");

        Assert.Equal("COL_1", result);
    }

    [Fact]
    public void QuoteIfNecessary_EmptyIdentifier_ReturnsQuoted()
    {
        var result = IdentifierQuoteNormalizer.QuoteIfNecessary(string.Empty);

        Assert.Equal("\"\"", result);
    }
}
