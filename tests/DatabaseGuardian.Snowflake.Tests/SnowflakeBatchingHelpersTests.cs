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
    public void ChunkBy_SplitsItemsIntoExpectedChunkSizes()
    {
        var items = Enumerable.Range(1, 7).ToArray();

        var chunks = SnowflakeBatchingHelpers.ChunkBy(items, 3).ToArray();

        Assert.Equal(3, chunks.Length);
        Assert.Equal(new[] { 1, 2, 3 }, chunks[0]);
        Assert.Equal(new[] { 4, 5, 6 }, chunks[1]);
        Assert.Equal(new[] { 7 }, chunks[2]);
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
}
