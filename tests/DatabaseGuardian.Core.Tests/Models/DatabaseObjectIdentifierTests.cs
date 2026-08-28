using DatabaseGuardian.Core.Enums;
using DatabaseGuardian.Core.Models;
using Xunit;

namespace DatabaseGuardian.Core.Tests.Models;

public class DatabaseObjectIdentifierTests
{
    [Fact]
    public void FullyQualifiedName_WithoutSignature_ReturnsDotSeparatedParts()
    {
        var identifier = new DatabaseObjectIdentifier(DatabaseObjectType.Table, "MyDb", "dbo", "Users", null);

        var result = identifier.FullyQualifiedName;

        Assert.Equal("MyDb.dbo.Users", result);
    }

    [Fact]
    public void FullyQualifiedName_WithSignatureAlreadyParenthesized_AppendsSignatureAsIs()
    {
        var identifier = new DatabaseObjectIdentifier(DatabaseObjectType.Procedure, "MyDb", "dbo", "GetUser", "(int id)");

        var result = identifier.FullyQualifiedName;

        Assert.Equal("MyDb.dbo.GetUser(int id)", result);
    }

    [Fact]
    public void FullyQualifiedName_WithSignatureNotParenthesized_WrapsSignatureInParentheses()
    {
        var identifier = new DatabaseObjectIdentifier(DatabaseObjectType.Function, "MyDb", "dbo", "Calc", "int a, int b");

        var result = identifier.FullyQualifiedName;

        Assert.Equal("MyDb.dbo.Calc(int a, int b)", result);
    }

    [Fact]
    public void FullyQualifiedName_WithWhitespaceSignature_TreatsAsNoSignature()
    {
        var identifier = new DatabaseObjectIdentifier(DatabaseObjectType.View, "MyDb", "dbo", "ActiveUsers", "   ");

        var result = identifier.FullyQualifiedName;

        Assert.Equal("MyDb.dbo.ActiveUsers", result);
    }

    [Fact]
    public void FullyQualifiedName_WithEmptySignature_TreatsAsNoSignature()
    {
        var identifier = new DatabaseObjectIdentifier(DatabaseObjectType.View, "MyDb", "dbo", "ActiveUsers", "");

        var result = identifier.FullyQualifiedName;

        Assert.Equal("MyDb.dbo.ActiveUsers", result);
    }

    [Fact]
    public void FullyQualifiedName_SignatureWithLeadingAndTrailingWhitespace_TrimsSignature()
    {
        var identifier = new DatabaseObjectIdentifier(DatabaseObjectType.Procedure, "DB", "sch", "Proc", "  int x  ");

        var result = identifier.FullyQualifiedName;

        Assert.Equal("DB.sch.Proc(int x)", result);
    }

    [Fact]
    public void ToString_WithoutSignature_ReturnsSameAsFullyQualifiedName()
    {
        var identifier = new DatabaseObjectIdentifier(DatabaseObjectType.Table, "MyDb", "dbo", "Orders", null);

        var result = identifier.ToString();

        Assert.Equal(identifier.FullyQualifiedName, result);
    }

    [Fact]
    public void ToString_WithSignature_ReturnsSameAsFullyQualifiedName()
    {
        var identifier = new DatabaseObjectIdentifier(DatabaseObjectType.Procedure, "MyDb", "dbo", "AddOrder", "int qty");

        var result = identifier.ToString();

        Assert.Equal(identifier.FullyQualifiedName, result);
    }

    [Fact]
    public void ToString_ReturnsFullyQualifiedNameWithAllParts()
    {
        var identifier = new DatabaseObjectIdentifier(DatabaseObjectType.Function, "Prod", "sales", "TotalRevenue", null);

        var result = identifier.ToString();

        Assert.Equal("Prod.sales.TotalRevenue", result);
    }
}
