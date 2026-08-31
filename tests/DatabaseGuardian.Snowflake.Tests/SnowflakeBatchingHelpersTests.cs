using DatabaseGuardian.Core.Enums;
using DatabaseGuardian.Core.Models;
using DatabaseGuardian.Snowflake;
using Xunit;

namespace DatabaseGuardian.Snowflake.Tests;

public class SnowflakeBatchingHelpersTests
{
    [Fact]
    public void GroupIdentifiersByDatabaseAndType_GroupsByDatabaseAndType()
    {
        var identifiers = new[]
        {
            new DatabaseObjectIdentifier(DatabaseObjectType.Table, "ProdDb", "dbo", "Orders", null),
            new DatabaseObjectIdentifier(DatabaseObjectType.Table, "proddb", "dbo", "Customers", null),
            new DatabaseObjectIdentifier(DatabaseObjectType.View, "ProdDb", "dbo", "ActiveOrders", null),
            new DatabaseObjectIdentifier(DatabaseObjectType.Table, "AuditDb", "audit", "Events", null)
        };

        var grouped = SnowflakeBatchingHelpers.GroupIdentifiersByDatabaseAndType(identifiers);

        Assert.Equal(3, grouped.Count);
        Assert.Contains(grouped, group => group.Database.Equals("ProdDb", StringComparison.OrdinalIgnoreCase) && group.Type == DatabaseObjectType.Table && group.Identifiers.Count == 2);
        Assert.Contains(grouped, group => group.Database.Equals("ProdDb", StringComparison.OrdinalIgnoreCase) && group.Type == DatabaseObjectType.View && group.Identifiers.Count == 1);
        Assert.Contains(grouped, group => group.Database.Equals("AuditDb", StringComparison.OrdinalIgnoreCase) && group.Type == DatabaseObjectType.Table && group.Identifiers.Count == 1);
    }

    [Fact]
    public void BuildGetDdlQuery_ReturnsSingleObjectGetDdlStatement()
    {
        var sql = SnowflakeBatchingHelpers.BuildGetDdlQuery("TABLE", "MY_DB.MY_SCHEMA.MY_TABLE");

        Assert.Equal("SELECT GET_DDL('TABLE', 'MY_DB.MY_SCHEMA.MY_TABLE') AS DDL", sql);
    }

    [Fact]
    public void CalculateQueryHistoryWindow_UsesMinMaxWithDefaultBuffer()
    {
        var values = new[]
        {
            new DateTimeOffset(2025, 1, 2, 10, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2025, 1, 2, 12, 30, 0, TimeSpan.Zero),
            new DateTimeOffset(2025, 1, 2, 11, 0, 0, TimeSpan.Zero)
        };

        var range = SnowflakeBatchingHelpers.CalculateQueryHistoryWindow(values);

        Assert.NotNull(range);
        Assert.Equal(new DateTimeOffset(2025, 1, 2, 9, 0, 0, TimeSpan.Zero), range!.Value.Start);
        Assert.Equal(new DateTimeOffset(2025, 1, 2, 13, 30, 0, TimeSpan.Zero), range.Value.End);
    }

    [Fact]
    public void NormalizeSignatureFromShowArguments_StripsParameterNames()
    {
        var arguments = "(P_CALLDATE VARCHAR, P_OTHER NUMBER, P_FLAG BOOLEAN)";

        var signature = SnowflakeBatchingHelpers.NormalizeSignatureFromShowArguments(arguments);

        Assert.Equal("(VARCHAR, NUMBER, BOOLEAN)", signature);
    }

    [Fact]
    public void NormalizeSignatureFromShowArguments_HandlesSnowflakeShowFormat()
    {
        // Snowflake SHOW PROCEDURES returns "NAME(args) RETURN TYPE" — only "(args)" should be kept.
        var arguments = "SP_GET_SCE_CONTACTSCOMPLETED(TIMESTAMP_NTZ, TIMESTAMP_NTZ) RETURN TABLE ()";

        var signature = SnowflakeBatchingHelpers.NormalizeSignatureFromShowArguments(arguments);

        Assert.Equal("(TIMESTAMP_NTZ, TIMESTAMP_NTZ)", signature);
    }

    [Fact]
    public void NormalizeSignatureFromShowArguments_HandlesSnowflakeShowFormatWithParameterNames()
    {
        // SHOW output with named parameters and return type.
        var arguments = "MY_FUNC(P_START TIMESTAMP_NTZ, P_END TIMESTAMP_NTZ) RETURN VARCHAR";

        var signature = SnowflakeBatchingHelpers.NormalizeSignatureFromShowArguments(arguments);

        Assert.Equal("(TIMESTAMP_NTZ, TIMESTAMP_NTZ)", signature);
    }
}
