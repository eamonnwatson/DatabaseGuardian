using DatabaseGuardian.Core.Comparison.Parsing;
using Xunit;

namespace DatabaseGuardian.Core.Tests.Comparison.Parsing;

public class SnowflakeSqlParserTests
{
    [Fact]
    public void Parse_NullSql_ThrowsArgumentNullException()
    {
        // Arrange & Act
        var act = () => SnowflakeSqlParser.Parse(null!);

        // Assert
        Assert.Throws<ArgumentNullException>(act);
    }

    [Fact]
    public void Parse_ValidSql_ReturnsSuccessResult()
    {
        // Arrange
        var sql = "SELECT 1";

        // Act
        var result = SnowflakeSqlParser.Parse(sql);

        // Assert
        Assert.True(result.IsSuccess);
    }

    [Fact]
    public void Parse_ValidSql_SetsOriginalSql()
    {
        // Arrange
        var sql = "SELECT 1";

        // Act
        var result = SnowflakeSqlParser.Parse(sql);

        // Assert
        Assert.Equal(sql, result.Value.OriginalSql);
    }

    [Fact]
    public void Parse_ValidSql_SetsIsValidTrue()
    {
        // Arrange
        var sql = "SELECT 1";

        // Act
        var result = SnowflakeSqlParser.Parse(sql);

        // Assert
        Assert.True(result.Value.IsValid);
    }

    [Fact]
    public void Parse_EmptySql_ReturnsSuccessWithUnknownType()
    {
        // Arrange
        var sql = string.Empty;

        // Act
        var result = SnowflakeSqlParser.Parse(sql);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(SqlObjectType.Unknown, result.Value.ObjectType);
    }

    [Theory]
    [InlineData("CREATE OR REPLACE PROCEDURE my_proc()", 1)] // Procedure
    [InlineData("CREATE OR REPLACE FUNCTION my_fn()", 2)]    // Function
    [InlineData("CREATE OR REPLACE VIEW my_view AS SELECT 1", 3)] // View
    [InlineData("CREATE OR REPLACE TABLE my_table (id INT)", 4)] // Table
    [InlineData("CREATE TABLE my_table (id INT)", 4)]        // Table
    [InlineData("CREATE OR REPLACE TASK my_task SCHEDULE='1 minute' AS SELECT 1", 5)] // Task
    [InlineData("CREATE TASK my_task SCHEDULE='1 minute' AS SELECT 1", 5)] // Task
    [InlineData("CREATE OR REPLACE STREAM my_stream ON TABLE t", 6)] // Stream
    [InlineData("CREATE STREAM my_stream ON TABLE t", 6)]    // Stream
    [InlineData("SELECT * FROM t", 0)]                       // Unknown
    public void Parse_SqlWithKnownPattern_ReturnsExpectedObjectType(string sql, int expectedType)
    {
        // Act
        var result = SnowflakeSqlParser.Parse(sql);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal((SqlObjectType)expectedType, result.Value.ObjectType);
    }

    [Fact]
    public void Parse_ValidSql_SetsNormalizedSql()
    {
        // Arrange
        var sql = "CREATE OR REPLACE VIEW v AS SELECT 1";

        // Act
        var result = SnowflakeSqlParser.Parse(sql);

        // Assert
        Assert.Equal(sql, result.Value.NormalizedSql);
    }

    [Theory]
    [InlineData("create or replace procedure my_proc()")]
    [InlineData("CREATE OR REPLACE PROCEDURE my_proc()")]
    public void Parse_ProcedureSql_CaseInsensitiveDetection(string sql)
    {
        // Act
        var result = SnowflakeSqlParser.Parse(sql);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(SqlObjectType.Procedure, result.Value.ObjectType);
    }
}
