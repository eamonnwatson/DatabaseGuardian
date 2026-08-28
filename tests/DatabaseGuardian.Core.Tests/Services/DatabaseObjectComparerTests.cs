using DatabaseGuardian.Core.Enums;
using DatabaseGuardian.Core.Interfaces;
using DatabaseGuardian.Core.Models;
using DatabaseGuardian.Core.Services;
using FluentResults;
using Moq;
using Xunit;

namespace DatabaseGuardian.Core.Tests.Services;

public class DatabaseObjectComparerTests
{
    private readonly Mock<IDefinitionNormalizer> normalizerMock = new();
    private readonly Mock<IDefinitionHasher> hasherMock = new();
    private readonly Mock<IDefinitionDiffer> differMock = new();
    private readonly DatabaseObjectComparer sut;

    public DatabaseObjectComparerTests()
    {
        sut = new DatabaseObjectComparer(normalizerMock.Object, hasherMock.Object, differMock.Object);
    }

    private static DatabaseObjectIdentifier CreateIdentifier() =>
        new(DatabaseObjectType.Procedure, "TestDb", "dbo", "TestProc", null);

    [Fact]
    public void Compare_ExpectedIsNull_ReturnsFailure()
    {
        var result = sut.Compare(null!, null);

        Assert.True(result.IsFailed);
        Assert.Contains(result.Errors, e => e.Message.Contains("Expected database object cannot be null"));
    }

    [Fact]
    public void Compare_ExpectedDefinitionIsNull_ReturnsFailure()
    {
        var expected = new ExpectedDatabaseObject(CreateIdentifier(), null!, "path", null);

        var result = sut.Compare(expected, null);

        Assert.True(result.IsFailed);
        Assert.Contains(result.Errors, e => e.Message.Contains("Expected definition cannot be null"));
    }

    [Fact]
    public void Compare_ActualIsNull_ReturnsMissingStatus()
    {
        var identifier = CreateIdentifier();
        var expected = new ExpectedDatabaseObject(identifier, "CREATE PROC dbo.TestProc AS BEGIN END", "path", null);
        normalizerMock.Setup(n => n.Normalize(identifier.Type, "CREATE PROC dbo.TestProc AS BEGIN END")).Returns("normalized");
        hasherMock.Setup(h => h.ComputeHash("normalized")).Returns("hash123");

        var result = sut.Compare(expected, null);

        Assert.True(result.IsSuccess);
        Assert.Equal(ComparisonStatus.Missing, result.Value.Status);
        Assert.Equal("hash123", result.Value.ExpectedHash);
        Assert.Null(result.Value.ActualHash);
    }

    [Fact]
    public void Compare_ActualDefinitionIsNull_ReturnsFailure()
    {
        var identifier = CreateIdentifier();
        var expected = new ExpectedDatabaseObject(identifier, "CREATE PROC", "path", null);
        var actual = new ActualDatabaseObject(identifier, null!, null, null, false);
        normalizerMock.Setup(n => n.Normalize(identifier.Type, "CREATE PROC")).Returns("normalized");
        hasherMock.Setup(h => h.ComputeHash("normalized")).Returns("hash123");

        var result = sut.Compare(expected, actual);

        Assert.True(result.IsFailed);
        Assert.Contains(result.Errors, e => e.Message.Contains("Actual definition cannot be null"));
    }

    [Fact]
    public void Compare_DefinitionsMatch_ReturnsMatchStatus()
    {
        var identifier = CreateIdentifier();
        var expected = new ExpectedDatabaseObject(identifier, "CREATE PROC", "path", null);
        var actual = new ActualDatabaseObject(identifier, "CREATE PROC", null, null, false);
        normalizerMock.Setup(n => n.Normalize(identifier.Type, It.IsAny<string>())).Returns("normalized");
        hasherMock.Setup(h => h.ComputeHash("normalized")).Returns("samehash");

        var result = sut.Compare(expected, actual);

        Assert.True(result.IsSuccess);
        Assert.Equal(ComparisonStatus.Match, result.Value.Status);
        Assert.Equal("samehash", result.Value.ExpectedHash);
        Assert.Equal("samehash", result.Value.ActualHash);
    }

    [Fact]
    public void Compare_DefinitionsDiffer_ReturnsModifiedStatus()
    {
        var identifier = CreateIdentifier();
        var expected = new ExpectedDatabaseObject(identifier, "CREATE PROC v1", "path", null);
        var actual = new ActualDatabaseObject(identifier, "CREATE PROC v2", null, null, false);
        normalizerMock.Setup(n => n.Normalize(identifier.Type, "CREATE PROC v1")).Returns("normalizedExpected");
        normalizerMock.Setup(n => n.Normalize(identifier.Type, "CREATE PROC v2")).Returns("normalizedActual");
        hasherMock.Setup(h => h.ComputeHash("normalizedExpected")).Returns("hash1");
        hasherMock.Setup(h => h.ComputeHash("normalizedActual")).Returns("hash2");
        var diffModel = new DefinitionDiff([], []);
        differMock.Setup(d => d.CreateDiff("normalizedExpected", "normalizedActual")).Returns(Result.Ok(diffModel));

        var result = sut.Compare(expected, actual);

        Assert.True(result.IsSuccess);
        Assert.Equal(ComparisonStatus.Modified, result.Value.Status);
        Assert.Equal("hash1", result.Value.ExpectedHash);
        Assert.Equal("hash2", result.Value.ActualHash);
        Assert.Equal(diffModel, result.Value.DiffModel);
    }

    [Fact]
    public void Compare_DiffFails_ReturnsFailure()
    {
        var identifier = CreateIdentifier();
        var expected = new ExpectedDatabaseObject(identifier, "CREATE PROC v1", "path", null);
        var actual = new ActualDatabaseObject(identifier, "CREATE PROC v2", null, null, false);
        normalizerMock.Setup(n => n.Normalize(identifier.Type, "CREATE PROC v1")).Returns("normalizedExpected");
        normalizerMock.Setup(n => n.Normalize(identifier.Type, "CREATE PROC v2")).Returns("normalizedActual");
        hasherMock.Setup(h => h.ComputeHash("normalizedExpected")).Returns("hash1");
        hasherMock.Setup(h => h.ComputeHash("normalizedActual")).Returns("hash2");
        differMock.Setup(d => d.CreateDiff("normalizedExpected", "normalizedActual")).Returns(Result.Fail<DefinitionDiff>("diff error"));

        var result = sut.Compare(expected, actual);

        Assert.True(result.IsFailed);
        Assert.Contains(result.Errors, e => e.Message.Contains("diff error"));
    }

    [Fact]
    public void Compare_ActualIsNull_IdentifierIsPreserved()
    {
        var identifier = CreateIdentifier();
        var expected = new ExpectedDatabaseObject(identifier, "CREATE PROC", "path", null);
        normalizerMock.Setup(n => n.Normalize(identifier.Type, "CREATE PROC")).Returns("n");
        hasherMock.Setup(h => h.ComputeHash("n")).Returns("h");

        var result = sut.Compare(expected, null);

        Assert.Equal(identifier, result.Value.Identifier);
    }

    [Fact]
    public void Compare_DefinitionsMatch_LastAlteredIsPreserved()
    {
        var identifier = CreateIdentifier();
        var lastAltered = DateTimeOffset.UtcNow;
        var expected = new ExpectedDatabaseObject(identifier, "CREATE PROC", "path", null);
        var actual = new ActualDatabaseObject(identifier, "CREATE PROC", lastAltered, "admin", false);
        normalizerMock.Setup(n => n.Normalize(identifier.Type, It.IsAny<string>())).Returns("normalized");
        hasherMock.Setup(h => h.ComputeHash("normalized")).Returns("samehash");

        var result = sut.Compare(expected, actual);

        Assert.Equal(lastAltered, result.Value.LastAltered);
        Assert.Equal("admin", result.Value.LastAlteredBy);
    }
}
