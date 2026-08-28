using DatabaseGuardian.Core.Comparison.Normalizers;
using Xunit;

namespace DatabaseGuardian.Core.Tests.Comparison.Normalizers;

public class SnowflakeTypeNormalizerTests
{
    // NormalizeTypes tests

    [Fact]
    public void NormalizeTypes_NullDefinition_ThrowsArgumentNullException()
    {
        var act = () => SnowflakeTypeNormalizer.NormalizeTypes(null!);

        Assert.Throws<ArgumentNullException>(act);
    }

    [Fact]
    public void NormalizeTypes_EmptyString_ReturnsEmpty()
    {
        var result = SnowflakeTypeNormalizer.NormalizeTypes(string.Empty);

        Assert.Equal(string.Empty, result);
    }

    [Fact]
    public void NormalizeTypes_NoKnownTypes_ReturnsUnchanged()
    {
        var definition = "CREATE TABLE foo (id INT, name NVARCHAR(100))";

        var result = SnowflakeTypeNormalizer.NormalizeTypes(definition);

        Assert.Equal(definition, result);
    }

    [Theory]
    [InlineData("TIMESTAMP_NTZ", "TIMESTAMP_NTZ(9)")]
    [InlineData("TIMESTAMP_LTZ", "TIMESTAMP_LTZ(9)")]
    [InlineData("TIMESTAMP_TZ", "TIMESTAMP_TZ(9)")]
    [InlineData("TIMESTAMP", "TIMESTAMP(9)")]
    [InlineData("DATETIME", "DATETIME(9)")]
    [InlineData("TIME", "TIME(9)")]
    [InlineData("VARCHAR", "VARCHAR(16777216)")]
    [InlineData("STRING", "STRING(16777216)")]
    [InlineData("TEXT", "TEXT(16777216)")]
    [InlineData("CHAR", "CHAR(1)")]
    [InlineData("BINARY", "BINARY(8388608)")]
    [InlineData("VARBINARY", "VARBINARY(8388608)")]
    [InlineData("NUMBER", "NUMBER(38,0)")]
    [InlineData("DECIMAL", "DECIMAL(38,0)")]
    [InlineData("NUMERIC", "NUMERIC(38,0)")]
    public void NormalizeTypes_KnownTypeWithoutPrecision_AddsDefaultPrecision(string input, string expected)
    {
        var result = SnowflakeTypeNormalizer.NormalizeTypes(input);

        Assert.Equal(expected, result);
    }

    [Theory]
    [InlineData("TIMESTAMP_NTZ(9)", "TIMESTAMP_NTZ(9)")]
    [InlineData("VARCHAR(16777216)", "VARCHAR(16777216)")]
    [InlineData("NUMBER(38,0)", "NUMBER(38,0)")]
    [InlineData("CHAR(1)", "CHAR(1)")]
    public void NormalizeTypes_KnownTypeWithDefaultPrecision_ReturnsSameDefaultPrecision(string input, string expected)
    {
        var result = SnowflakeTypeNormalizer.NormalizeTypes(input);

        Assert.Equal(expected, result);
    }

    [Theory]
    [InlineData("TIMESTAMP_NTZ(3)", "TIMESTAMP_NTZ(3)")]
    [InlineData("VARCHAR(255)", "VARCHAR(255)")]
    [InlineData("NUMBER(10,2)", "NUMBER(10,2)")]
    [InlineData("CHAR(5)", "CHAR(5)")]
    public void NormalizeTypes_KnownTypeWithNonDefaultPrecision_ReturnedUnchanged(string input, string expected)
    {
        var result = SnowflakeTypeNormalizer.NormalizeTypes(input);

        Assert.Equal(expected, result);
    }

    [Fact]
    public void NormalizeTypes_LowercaseType_NormalizesCorrectly()
    {
        var result = SnowflakeTypeNormalizer.NormalizeTypes("varchar");

        Assert.Equal("VARCHAR(16777216)", result);
    }

    [Fact]
    public void NormalizeTypes_MixedCaseType_NormalizesCorrectly()
    {
        var result = SnowflakeTypeNormalizer.NormalizeTypes("Varchar");

        Assert.Equal("VARCHAR(16777216)", result);
    }

    [Fact]
    public void NormalizeTypes_MultipleTypesInDefinition_NormalizesAll()
    {
        var definition = "col1 VARCHAR, col2 TIMESTAMP_NTZ, col3 NUMBER";

        var result = SnowflakeTypeNormalizer.NormalizeTypes(definition);

        Assert.Equal("col1 VARCHAR(16777216), col2 TIMESTAMP_NTZ(9), col3 NUMBER(38,0)", result);
    }

    [Fact]
    public void NormalizeTypes_TypeWithDefaultPrecisionAndWhitespace_NormalizesToDefault()
    {
        // Explicit precision with spaces matching default
        var result = SnowflakeTypeNormalizer.NormalizeTypes("NUMBER( 38 , 0 )");

        Assert.Equal("NUMBER(38,0)", result);
    }

    // IsDefaultPrecision tests

    [Fact]
    public void IsDefaultPrecision_NullTypeSpec_ThrowsArgumentNullException()
    {
        var act = () => { SnowflakeTypeNormalizer.IsDefaultPrecision(null!); };

        Assert.Throws<ArgumentNullException>(act);
    }

    [Fact]
    public void IsDefaultPrecision_UnknownType_ReturnsFalse()
    {
        var result = SnowflakeTypeNormalizer.IsDefaultPrecision("INT");

        Assert.False(result);
    }

    [Fact]
    public void IsDefaultPrecision_NoMatchAtAll_ReturnsFalse()
    {
        var result = SnowflakeTypeNormalizer.IsDefaultPrecision("foo bar baz qux");

        Assert.False(result);
    }

    [Theory]
    [InlineData("TIMESTAMP_NTZ")]
    [InlineData("TIMESTAMP_LTZ")]
    [InlineData("TIMESTAMP_TZ")]
    [InlineData("TIMESTAMP")]
    [InlineData("DATETIME")]
    [InlineData("TIME")]
    [InlineData("VARCHAR")]
    [InlineData("STRING")]
    [InlineData("TEXT")]
    [InlineData("CHAR")]
    [InlineData("CHARACTER")]
    [InlineData("BINARY")]
    [InlineData("VARBINARY")]
    [InlineData("NUMBER")]
    [InlineData("DECIMAL")]
    [InlineData("NUMERIC")]
    public void IsDefaultPrecision_KnownTypeWithoutPrecision_ReturnsTrue(string typeSpec)
    {
        var result = SnowflakeTypeNormalizer.IsDefaultPrecision(typeSpec);

        Assert.True(result);
    }

    [Theory]
    [InlineData("TIMESTAMP_NTZ(9)")]
    [InlineData("VARCHAR(16777216)")]
    [InlineData("NUMBER(38,0)")]
    [InlineData("CHAR(1)")]
    [InlineData("TIME(9)")]
    public void IsDefaultPrecision_KnownTypeWithExactDefaultPrecision_ReturnsTrue(string typeSpec)
    {
        var result = SnowflakeTypeNormalizer.IsDefaultPrecision(typeSpec);

        Assert.True(result);
    }

    [Theory]
    [InlineData("TIMESTAMP_NTZ(3)")]
    [InlineData("VARCHAR(255)")]
    [InlineData("NUMBER(10,2)")]
    [InlineData("CHAR(5)")]
    public void IsDefaultPrecision_KnownTypeWithNonDefaultPrecision_ReturnsFalse(string typeSpec)
    {
        var result = SnowflakeTypeNormalizer.IsDefaultPrecision(typeSpec);

        Assert.False(result);
    }

    [Fact]
    public void IsDefaultPrecision_LowercaseTypeWithoutPrecision_ReturnsTrue()
    {
        var result = SnowflakeTypeNormalizer.IsDefaultPrecision("varchar");

        Assert.True(result);
    }

    [Fact]
    public void IsDefaultPrecision_DefaultPrecisionWithWhitespace_ReturnsTrue()
    {
        var result = SnowflakeTypeNormalizer.IsDefaultPrecision("NUMBER( 38 , 0 )");

        Assert.True(result);
    }

    [Fact]
    public void IsDefaultPrecision_DefaultPrecisionCaseInsensitive_ReturnsTrue()
    {
        // OrdinalIgnoreCase comparison - precision itself is numeric but still valid test
        var result = SnowflakeTypeNormalizer.IsDefaultPrecision("number(38,0)");

        Assert.True(result);
    }
}
