using DatabaseGuardian.Core.Enums;
using DatabaseGuardian.Core.Interfaces;
using DatabaseGuardian.Core.Models;
using DatabaseGuardian.Core.Options;
using DatabaseGuardian.Core.Services;
using FluentResults;
using Microsoft.Extensions.Options;
using Moq;
using Xunit;

namespace DatabaseGuardian.Core.Tests.Services;

public class DriftDetectionServiceTests
{
    private static readonly DatabaseObjectIdentifier SomeIdentifier = new(DatabaseObjectType.View, "DB", "dbo", "MyView", null);

    private static DriftDetectionService CreateService(
        Mock<IExpectedObjectProvider> expectedProvider,
        Mock<IActualObjectProvider> actualProvider,
        Mock<IDatabaseObjectComparer> comparer,
        bool includeAllDefinitions = false)
    {
        var options = new Mock<IOptions<DriftDetectionOptions>>();
        options.Setup(o => o.Value).Returns(new DriftDetectionOptions { IncludeAllDefinitions = includeAllDefinitions });
        var logger = Microsoft.Extensions.Logging.Abstractions.NullLogger<DriftDetectionService>.Instance;
        return new DriftDetectionService(expectedProvider.Object, actualProvider.Object, comparer.Object, options.Object, logger);
    }

    private static ExpectedDatabaseObject MakeExpected(DatabaseObjectIdentifier? id = null) =>
        new(id ?? SomeIdentifier, "SELECT 1", "path/to/file.sql", null);

    private static ActualDatabaseObject MakeActual(DatabaseObjectIdentifier? id = null, bool isAltered = true) =>
        new(id ?? SomeIdentifier, "SELECT 1", DateTimeOffset.UtcNow, "user1", isAltered);

    [Fact]
    public async Task CheckAsync_ExpectedProviderFails_ReturnsFail()
    {
        var expectedProvider = new Mock<IExpectedObjectProvider>();
        var actualProvider = new Mock<IActualObjectProvider>();
        var comparer = new Mock<IDatabaseObjectComparer>();

        expectedProvider
            .Setup(p => p.GetObjectsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Fail<IReadOnlyCollection<ExpectedDatabaseObject>>("expected error"));

        var service = CreateService(expectedProvider, actualProvider, comparer);

        var result = await service.CheckAsync(DateTimeOffset.UtcNow, TestContext.Current.CancellationToken);

        Assert.True(result.IsFailed);
        Assert.Contains(result.Errors, e => e.Message == "expected error");
    }

    [Fact]
    public async Task CheckAsync_ActualProviderFails_ReturnsFail()
    {
        var expectedProvider = new Mock<IExpectedObjectProvider>();
        var actualProvider = new Mock<IActualObjectProvider>();
        var comparer = new Mock<IDatabaseObjectComparer>();
        var expected = MakeExpected();

        expectedProvider
            .Setup(p => p.GetObjectsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Ok<IReadOnlyCollection<ExpectedDatabaseObject>>([expected]));

        actualProvider
            .Setup(p => p.GetObjectsAsync(It.IsAny<IReadOnlyCollection<DatabaseObjectIdentifier>>(), It.IsAny<DateTimeOffset>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Fail<IReadOnlyCollection<ActualDatabaseObject>>("actual error"));

        var service = CreateService(expectedProvider, actualProvider, comparer);

        var result = await service.CheckAsync(DateTimeOffset.UtcNow, TestContext.Current.CancellationToken);

        Assert.True(result.IsFailed);
        Assert.Contains(result.Errors, e => e.Message == "actual error");
    }

    [Fact]
    public async Task CheckAsync_ComparerSucceeds_ReturnsComparisonResultInCollection()
    {
        var expectedProvider = new Mock<IExpectedObjectProvider>();
        var actualProvider = new Mock<IActualObjectProvider>();
        var comparer = new Mock<IDatabaseObjectComparer>();
        var expected = MakeExpected();
        var actual = MakeActual(isAltered: true);
        var comparisonResult = new ComparisonResult(SomeIdentifier, ComparisonStatus.Match, "hash", "hash", "SELECT 1", "SELECT 1", null, null, null, null, null);

        expectedProvider
            .Setup(p => p.GetObjectsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Ok<IReadOnlyCollection<ExpectedDatabaseObject>>([expected]));

        actualProvider
            .Setup(p => p.GetObjectsAsync(It.IsAny<IReadOnlyCollection<DatabaseObjectIdentifier>>(), It.IsAny<DateTimeOffset>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Ok<IReadOnlyCollection<ActualDatabaseObject>>([actual]));

        comparer
            .Setup(c => c.Compare(expected, actual))
            .Returns(Result.Ok(comparisonResult));

        var service = CreateService(expectedProvider, actualProvider, comparer);

        var result = await service.CheckAsync(DateTimeOffset.UtcNow, TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        var item = Assert.Single(result.Value);
        Assert.Equal(ComparisonStatus.Match, item.Status);
    }

    [Fact]
    public async Task CheckAsync_ComparerFails_ReturnsErrorComparisonResult()
    {
        var expectedProvider = new Mock<IExpectedObjectProvider>();
        var actualProvider = new Mock<IActualObjectProvider>();
        var comparer = new Mock<IDatabaseObjectComparer>();
        var expected = MakeExpected();
        var actual = MakeActual(isAltered: true);
        var hashResult = new ComparisonResult(SomeIdentifier, ComparisonStatus.Match, "expectedHash", "expectedHash", "SELECT 1", "SELECT 1", null, null, null, null, null);

        expectedProvider
            .Setup(p => p.GetObjectsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Ok<IReadOnlyCollection<ExpectedDatabaseObject>>([expected]));

        actualProvider
            .Setup(p => p.GetObjectsAsync(It.IsAny<IReadOnlyCollection<DatabaseObjectIdentifier>>(), It.IsAny<DateTimeOffset>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Ok<IReadOnlyCollection<ActualDatabaseObject>>([actual]));

        comparer
            .Setup(c => c.Compare(expected, actual))
            .Returns(Result.Fail<ComparisonResult>("compare failed"));

        // ComputeExpectedHash calls Compare with a non-altered actual
        comparer
            .Setup(c => c.Compare(expected, It.Is<ActualDatabaseObject>(a => !a.IsAltered)))
            .Returns(Result.Ok(hashResult));

        var service = CreateService(expectedProvider, actualProvider, comparer);

        var result = await service.CheckAsync(DateTimeOffset.UtcNow, TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        var item = Assert.Single(result.Value);
        Assert.Equal(ComparisonStatus.Error, item.Status);
        Assert.Equal("compare failed", item.ErrorMessage);
    }

    [Fact]
    public async Task CheckAsync_ComparerThrows_ReturnsErrorComparisonResultWithExceptionMessage()
    {
        var expectedProvider = new Mock<IExpectedObjectProvider>();
        var actualProvider = new Mock<IActualObjectProvider>();
        var comparer = new Mock<IDatabaseObjectComparer>();
        var expected = MakeExpected();
        var actual = MakeActual(isAltered: true);
        var hashResult = new ComparisonResult(SomeIdentifier, ComparisonStatus.Match, "expectedHash", "expectedHash", "SELECT 1", "SELECT 1", null, null, null, null, null);

        expectedProvider
            .Setup(p => p.GetObjectsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Ok<IReadOnlyCollection<ExpectedDatabaseObject>>([expected]));

        actualProvider
            .Setup(p => p.GetObjectsAsync(It.IsAny<IReadOnlyCollection<DatabaseObjectIdentifier>>(), It.IsAny<DateTimeOffset>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Ok<IReadOnlyCollection<ActualDatabaseObject>>([actual]));

        comparer
            .Setup(c => c.Compare(expected, actual))
            .Throws(new InvalidOperationException("boom"));

        // ComputeExpectedHash calls Compare with a non-altered actual
        comparer
            .Setup(c => c.Compare(expected, It.Is<ActualDatabaseObject>(a => !a.IsAltered)))
            .Returns(Result.Ok(hashResult));

        var service = CreateService(expectedProvider, actualProvider, comparer);

        var result = await service.CheckAsync(DateTimeOffset.UtcNow, TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        var item = Assert.Single(result.Value);
        Assert.Equal(ComparisonStatus.Error, item.Status);
        Assert.Equal("boom", item.ErrorMessage);
    }

    [Fact]
    public async Task CheckAsync_NotIncludeAllDefinitions_ActualNotAltered_ReturnsNotChecked()
    {
        var expectedProvider = new Mock<IExpectedObjectProvider>();
        var actualProvider = new Mock<IActualObjectProvider>();
        var comparer = new Mock<IDatabaseObjectComparer>();
        var expected = MakeExpected();
        var actual = MakeActual(isAltered: false);
        var hashResult = new ComparisonResult(SomeIdentifier, ComparisonStatus.Match, "expectedHash", "expectedHash", "SELECT 1", "SELECT 1", null, null, null, null, null);

        expectedProvider
            .Setup(p => p.GetObjectsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Ok<IReadOnlyCollection<ExpectedDatabaseObject>>([expected]));

        actualProvider
            .Setup(p => p.GetObjectsAsync(It.IsAny<IReadOnlyCollection<DatabaseObjectIdentifier>>(), It.IsAny<DateTimeOffset>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Ok<IReadOnlyCollection<ActualDatabaseObject>>([actual]));

        // ComputeExpectedHash calls Compare with a non-altered actual
        comparer
            .Setup(c => c.Compare(expected, It.Is<ActualDatabaseObject>(a => !a.IsAltered)))
            .Returns(Result.Ok(hashResult));

        var service = CreateService(expectedProvider, actualProvider, comparer, includeAllDefinitions: false);

        var result = await service.CheckAsync(DateTimeOffset.UtcNow, TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        var item = Assert.Single(result.Value);
        Assert.Equal(ComparisonStatus.NotChecked, item.Status);
    }

    [Fact]
    public async Task CheckAsync_IncludeAllDefinitions_ActualNotAltered_StillCompares()
    {
        var expectedProvider = new Mock<IExpectedObjectProvider>();
        var actualProvider = new Mock<IActualObjectProvider>();
        var comparer = new Mock<IDatabaseObjectComparer>();
        var expected = MakeExpected();
        var actual = MakeActual(isAltered: false);
        var comparisonResult = new ComparisonResult(SomeIdentifier, ComparisonStatus.Match, "hash", "hash", "SELECT 1", "SELECT 1", null, null, null, null, null);

        expectedProvider
            .Setup(p => p.GetObjectsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Ok<IReadOnlyCollection<ExpectedDatabaseObject>>([expected]));

        actualProvider
            .Setup(p => p.GetObjectsAsync(It.IsAny<IReadOnlyCollection<DatabaseObjectIdentifier>>(), It.IsAny<DateTimeOffset>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Ok<IReadOnlyCollection<ActualDatabaseObject>>([actual]));

        comparer
            .Setup(c => c.Compare(expected, actual))
            .Returns(Result.Ok(comparisonResult));

        var service = CreateService(expectedProvider, actualProvider, comparer, includeAllDefinitions: true);

        var result = await service.CheckAsync(DateTimeOffset.UtcNow, TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        var item = Assert.Single(result.Value);
        Assert.Equal(ComparisonStatus.Match, item.Status);
        comparer.Verify(c => c.Compare(expected, actual), Times.Once);
    }

    [Fact]
    public async Task CheckAsync_ActualObjectMissing_PassesNullToComparer()
    {
        var expectedProvider = new Mock<IExpectedObjectProvider>();
        var actualProvider = new Mock<IActualObjectProvider>();
        var comparer = new Mock<IDatabaseObjectComparer>();
        var expected = MakeExpected();
        var comparisonResult = new ComparisonResult(SomeIdentifier, ComparisonStatus.Missing, "hash", null, "SELECT 1", null, null, null, null, null, null);

        expectedProvider
            .Setup(p => p.GetObjectsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Ok<IReadOnlyCollection<ExpectedDatabaseObject>>([expected]));

        actualProvider
            .Setup(p => p.GetObjectsAsync(It.IsAny<IReadOnlyCollection<DatabaseObjectIdentifier>>(), It.IsAny<DateTimeOffset>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Ok<IReadOnlyCollection<ActualDatabaseObject>>([]));

        comparer
            .Setup(c => c.Compare(expected, null))
            .Returns(Result.Ok(comparisonResult));

        var service = CreateService(expectedProvider, actualProvider, comparer);

        var result = await service.CheckAsync(DateTimeOffset.UtcNow, TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        var item = Assert.Single(result.Value);
        Assert.Equal(ComparisonStatus.Missing, item.Status);
    }

    [Fact]
    public async Task CheckAsync_EmptyExpectedObjects_ReturnsEmptyCollection()
    {
        var expectedProvider = new Mock<IExpectedObjectProvider>();
        var actualProvider = new Mock<IActualObjectProvider>();
        var comparer = new Mock<IDatabaseObjectComparer>();

        expectedProvider
            .Setup(p => p.GetObjectsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Ok<IReadOnlyCollection<ExpectedDatabaseObject>>([]));

        actualProvider
            .Setup(p => p.GetObjectsAsync(It.IsAny<IReadOnlyCollection<DatabaseObjectIdentifier>>(), It.IsAny<DateTimeOffset>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Ok<IReadOnlyCollection<ActualDatabaseObject>>([]));

        var service = CreateService(expectedProvider, actualProvider, comparer);

        var result = await service.CheckAsync(DateTimeOffset.UtcNow, TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value);
    }

    [Fact]
    public async Task CheckAsync_CancellationRequested_ThrowsOperationCanceledException()
    {
        var expectedProvider = new Mock<IExpectedObjectProvider>();
        var actualProvider = new Mock<IActualObjectProvider>();
        var comparer = new Mock<IDatabaseObjectComparer>();
        var expected = MakeExpected();

        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        expectedProvider
            .Setup(p => p.GetObjectsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Ok<IReadOnlyCollection<ExpectedDatabaseObject>>([expected]));

        actualProvider
            .Setup(p => p.GetObjectsAsync(It.IsAny<IReadOnlyCollection<DatabaseObjectIdentifier>>(), It.IsAny<DateTimeOffset>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Ok<IReadOnlyCollection<ActualDatabaseObject>>([MakeActual()]));

        var service = CreateService(expectedProvider, actualProvider, comparer);

        await Assert.ThrowsAsync<OperationCanceledException>(() => service.CheckAsync(DateTimeOffset.UtcNow, cts.Token));
    }

    [Fact]
    public async Task CheckAsync_MultipleExpectedObjects_ReturnsResultForEach()
    {
        var expectedProvider = new Mock<IExpectedObjectProvider>();
        var actualProvider = new Mock<IActualObjectProvider>();
        var comparer = new Mock<IDatabaseObjectComparer>();

        var id1 = new DatabaseObjectIdentifier(DatabaseObjectType.View, "DB", "dbo", "View1", null);
        var id2 = new DatabaseObjectIdentifier(DatabaseObjectType.View, "DB", "dbo", "View2", null);
        var expected1 = new ExpectedDatabaseObject(id1, "SELECT 1", "p1.sql", null);
        var expected2 = new ExpectedDatabaseObject(id2, "SELECT 2", "p2.sql", null);
        var actual1 = new ActualDatabaseObject(id1, "SELECT 1", DateTimeOffset.UtcNow, "u", true);
        var actual2 = new ActualDatabaseObject(id2, "SELECT 2", DateTimeOffset.UtcNow, "u", true);
        var cr1 = new ComparisonResult(id1, ComparisonStatus.Match, "h1", "h1", "SELECT 1", "SELECT 1", null, null, null, null, null);
        var cr2 = new ComparisonResult(id2, ComparisonStatus.Modified, "h2", "h2x", "SELECT 2", "SELECT 2x", null, null, null, null, null);

        expectedProvider
            .Setup(p => p.GetObjectsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Ok<IReadOnlyCollection<ExpectedDatabaseObject>>([expected1, expected2]));

        actualProvider
            .Setup(p => p.GetObjectsAsync(It.IsAny<IReadOnlyCollection<DatabaseObjectIdentifier>>(), It.IsAny<DateTimeOffset>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Ok<IReadOnlyCollection<ActualDatabaseObject>>([actual1, actual2]));

        comparer.Setup(c => c.Compare(expected1, actual1)).Returns(Result.Ok(cr1));
        comparer.Setup(c => c.Compare(expected2, actual2)).Returns(Result.Ok(cr2));

        var service = CreateService(expectedProvider, actualProvider, comparer);

        var result = await service.CheckAsync(DateTimeOffset.UtcNow, TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.Count);
    }
}
