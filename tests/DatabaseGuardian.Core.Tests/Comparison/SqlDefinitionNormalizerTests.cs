using DatabaseGuardian.Core.Comparison;
using DatabaseGuardian.Core.Enums;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace DatabaseGuardian.Core.Tests.Comparison;

public class SqlDefinitionNormalizerTests
{
    private readonly SqlDefinitionNormalizer normalizer = new(NullLogger<SqlDefinitionNormalizer>.Instance);

    [Fact]
    public void Normalize_IdenticalDefinitions_Match()
    {
        // Arrange
        var definition1 = "CREATE OR REPLACE PROCEDURE TEST_PROC()\nRETURNS VARCHAR\nAS\nBEGIN\n  RETURN 'TEST';\nEND;\n";
        var definition2 = "CREATE OR REPLACE PROCEDURE TEST_PROC()\nRETURNS VARCHAR\nAS\nBEGIN\n  RETURN 'TEST';\nEND;\n";

        // Act
        var normalized1 = normalizer.Normalize(DatabaseObjectType.Procedure, definition1);
        var normalized2 = normalizer.Normalize(DatabaseObjectType.Procedure, definition2);

        // Assert
        Assert.Equal(normalized1, normalized2);
    }

    [Fact]
    public void Normalize_DifferentIndentation_Match()
    {
        // Arrange
        var definition1 = "CREATE OR REPLACE PROCEDURE TEST_PROC()\nRETURNS VARCHAR\nAS\nBEGIN\n  RETURN 'TEST';\nEND;\n";
        var definition2 = "CREATE OR REPLACE PROCEDURE TEST_PROC()\nRETURNS VARCHAR\nAS\nBEGIN\n    RETURN 'TEST';\nEND;\n";

        // Act
        var normalized1 = normalizer.Normalize(DatabaseObjectType.Procedure, definition1);
        var normalized2 = normalizer.Normalize(DatabaseObjectType.Procedure, definition2);

        // Assert
        Assert.Equal(normalized1, normalized2);
    }

    [Fact]
    public void Normalize_DifferentLineEndings_Match()
    {
        // Arrange
        var definition1 = "CREATE OR REPLACE PROCEDURE TEST_PROC()\r\nRETURNS VARCHAR\r\nAS\r\nBEGIN\r\n  RETURN 'TEST';\r\nEND;\r\n";
        var definition2 = "CREATE OR REPLACE PROCEDURE TEST_PROC()\nRETURNS VARCHAR\nAS\nBEGIN\n  RETURN 'TEST';\nEND;\n";

        // Act
        var normalized1 = normalizer.Normalize(DatabaseObjectType.Procedure, definition1);
        var normalized2 = normalizer.Normalize(DatabaseObjectType.Procedure, definition2);

        // Assert
        Assert.Equal(normalized1, normalized2);
    }

    [Fact]
    public void Normalize_MultipleSpacesVsSingleSpace_Match()
    {
        // Arrange
        var definition1 = "CREATE  OR  REPLACE  PROCEDURE  TEST_PROC()\nRETURNS VARCHAR\nAS\nBEGIN\n  RETURN 'TEST';\nEND;\n";
        var definition2 = "CREATE OR REPLACE PROCEDURE TEST_PROC()\nRETURNS VARCHAR\nAS\nBEGIN\n  RETURN 'TEST';\nEND;\n";

        // Act
        var normalized1 = normalizer.Normalize(DatabaseObjectType.Procedure, definition1);
        var normalized2 = normalizer.Normalize(DatabaseObjectType.Procedure, definition2);

        // Assert
        Assert.Equal(normalized1, normalized2);
    }

    [Fact]
    public void Normalize_IdentifierQuoting_Match()
    {
        // Arrange
        var definition1 = "CREATE OR REPLACE PROCEDURE TEST_PROC(P_STARTDATE TIMESTAMP_NTZ)\nRETURNS VARCHAR\nAS\nBEGIN\n  RETURN 'TEST';\nEND;\n";
        var definition2 = "CREATE OR REPLACE PROCEDURE TEST_PROC(\"P_STARTDATE\" TIMESTAMP_NTZ)\nRETURNS VARCHAR\nAS\nBEGIN\n  RETURN 'TEST';\nEND;\n";

        // Act
        var normalized1 = normalizer.Normalize(DatabaseObjectType.Procedure, definition1);
        var normalized2 = normalizer.Normalize(DatabaseObjectType.Procedure, definition2);

        // Assert
        Assert.Equal(normalized1, normalized2);
    }

    [Fact]
    public void Normalize_TypePrecisionDefault_Match()
    {
        // Arrange
        var definition1 = "CREATE OR REPLACE PROCEDURE TEST_PROC(P_STARTDATE TIMESTAMP_NTZ)\nRETURNS VARCHAR\nAS\nBEGIN\n  RETURN 'TEST';\nEND;\n";
        var definition2 = "CREATE OR REPLACE PROCEDURE TEST_PROC(P_STARTDATE TIMESTAMP_NTZ(9))\nRETURNS VARCHAR\nAS\nBEGIN\n  RETURN 'TEST';\nEND;\n";

        // Act
        var normalized1 = normalizer.Normalize(DatabaseObjectType.Procedure, definition1);
        var normalized2 = normalizer.Normalize(DatabaseObjectType.Procedure, definition2);

        // Assert
        Assert.Equal(normalized1, normalized2);
    }

    [Fact]
    public void Normalize_ProcedureBodyEscaping_Match()
    {
        // Arrange - GitHub source without AS wrapper
        var githubDefinition = "CREATE OR REPLACE PROCEDURE TEST_PROC()\nRETURNS VARCHAR\nAS\nBEGIN\n  RETURN IFF(TRUE, 'Y', 'N');\nEND;\n";

        // Snowflake GET_DDL with AS '...' wrapper and escaped quotes
        var snowflakeDefinition = "CREATE OR REPLACE PROCEDURE TEST_PROC()\nRETURNS VARCHAR\nAS 'BEGIN\n  RETURN IFF(TRUE, ''Y'', ''N'');\nEND;'\n";

        // Act
        var normalizedGithub = normalizer.Normalize(DatabaseObjectType.Procedure, githubDefinition);
        var normalizedSnowflake = normalizer.Normalize(DatabaseObjectType.Procedure, snowflakeDefinition);

        // Assert
        Assert.Equal(normalizedGithub, normalizedSnowflake);
    }

    [Fact]
    public void Normalize_ProcedureAsWrapper_Match()
    {
        // Arrange - Source without wrapper
        var sourceDefinition = "CREATE OR REPLACE PROCEDURE TEST_PROC()\nRETURNS VARCHAR\nAS\nDECLARE\n  V_RESULT VARCHAR;\nBEGIN\n  V_RESULT := 'TEST';\n  RETURN V_RESULT;\nEND;\n";

        // Snowflake with AS '...' wrapper
        var snowflakeDefinition = "CREATE OR REPLACE PROCEDURE TEST_PROC()\nRETURNS VARCHAR\nAS 'DECLARE\n  V_RESULT VARCHAR;\nBEGIN\n  V_RESULT := ''TEST'';\n  RETURN V_RESULT;\nEND;'\n";

        // Act
        var normalizedSource = normalizer.Normalize(DatabaseObjectType.Procedure, sourceDefinition);
        var normalizedSnowflake = normalizer.Normalize(DatabaseObjectType.Procedure, snowflakeDefinition);

        // Assert
        Assert.Equal(normalizedSource, normalizedSnowflake);
    }

    [Fact]
    public void Normalize_ProcedureQualificationWithBom_Match()
    {
        // Arrange
        var qualifiedWithBom = "\uFEFFCREATE OR REPLACE PROCEDURE CXONEDEDICATED.MODELED.SP_AGR_GETREPEATCALLER(P_CALLDATE DATE DEFAULT NULL)";
        var unqualified = "CREATE OR REPLACE PROCEDURE SP_AGR_GETREPEATCALLER(P_CALLDATE DATE DEFAULT NULL)";

        // Act
        var normalizedQualifiedWithBom = normalizer.Normalize(DatabaseObjectType.Procedure, qualifiedWithBom);
        var normalizedUnqualified = normalizer.Normalize(DatabaseObjectType.Procedure, unqualified);

        // Assert
        Assert.Equal(normalizedUnqualified, normalizedQualifiedWithBom);
    }

    [Fact]
    public void Normalize_DifferentLiteralValues_ShouldDrift()
    {
        // Arrange
        var definition1 = "CREATE OR REPLACE PROCEDURE TEST_PROC()\nRETURNS VARCHAR\nAS\nBEGIN\n  WHERE STATUS = 'ACTIVE';\nEND;\n";
        var definition2 = "CREATE OR REPLACE PROCEDURE TEST_PROC()\nRETURNS VARCHAR\nAS\nBEGIN\n  WHERE STATUS = 'INACTIVE';\nEND;\n";

        // Act
        var normalized1 = normalizer.Normalize(DatabaseObjectType.Procedure, definition1);
        var normalized2 = normalizer.Normalize(DatabaseObjectType.Procedure, definition2);

        // Assert
        Assert.NotEqual(normalized1, normalized2);
    }

    [Fact]
    public void Normalize_DifferentJoinTypes_ShouldDrift()
    {
        // Arrange
        var definition1 = "CREATE OR REPLACE VIEW TEST_VIEW AS\nSELECT * FROM A INNER JOIN B ON A.ID = B.ID;\n";
        var definition2 = "CREATE OR REPLACE VIEW TEST_VIEW AS\nSELECT * FROM A LEFT JOIN B ON A.ID = B.ID;\n";

        // Act
        var normalized1 = normalizer.Normalize(DatabaseObjectType.View, definition1);
        var normalized2 = normalizer.Normalize(DatabaseObjectType.View, definition2);

        // Assert
        Assert.NotEqual(normalized1, normalized2);
    }

    [Fact]
    public void Normalize_DifferentWhereConditions_ShouldDrift()
    {
        // Arrange
        var definition1 = "CREATE OR REPLACE VIEW TEST_VIEW AS\nSELECT * FROM T WHERE STATUS = 'ACTIVE';\n";
        var definition2 = "CREATE OR REPLACE VIEW TEST_VIEW AS\nSELECT * FROM T WHERE STATUS = 'INACTIVE';\n";

        // Act
        var normalized1 = normalizer.Normalize(DatabaseObjectType.View, definition1);
        var normalized2 = normalizer.Normalize(DatabaseObjectType.View, definition2);

        // Assert
        Assert.NotEqual(normalized1, normalized2);
    }

    [Fact]
    public void Normalize_DifferentJoinConditions_ShouldDrift()
    {
        // Arrange
        var definition1 = "CREATE OR REPLACE VIEW TEST_VIEW AS\nSELECT * FROM A JOIN B ON A.ID = B.ID;\n";
        var definition2 = "CREATE OR REPLACE VIEW TEST_VIEW AS\nSELECT * FROM A JOIN B ON A.CODE = B.CODE;\n";

        // Act
        var normalized1 = normalizer.Normalize(DatabaseObjectType.View, definition1);
        var normalized2 = normalizer.Normalize(DatabaseObjectType.View, definition2);

        // Assert
        Assert.NotEqual(normalized1, normalized2);
    }

    [Fact]
    public void Normalize_DifferentColumnNames_ShouldDrift()
    {
        // Arrange
        var definition1 = "CREATE OR REPLACE VIEW TEST_VIEW AS\nSELECT COLUMN_A FROM TABLE1;\n";
        var definition2 = "CREATE OR REPLACE VIEW TEST_VIEW AS\nSELECT COLUMN_B FROM TABLE1;\n";

        // Act
        var normalized1 = normalizer.Normalize(DatabaseObjectType.View, definition1);
        var normalized2 = normalizer.Normalize(DatabaseObjectType.View, definition2);

        // Assert
        Assert.NotEqual(normalized1, normalized2);
    }

    [Fact]
    public void Normalize_DifferentFunctionExpressions_ShouldDrift()
    {
        // Arrange
        var definition1 = "CREATE OR REPLACE VIEW TEST_VIEW AS\nSELECT UPPER(NAME) FROM TABLE1;\n";
        var definition2 = "CREATE OR REPLACE VIEW TEST_VIEW AS\nSELECT LOWER(NAME) FROM TABLE1;\n";

        // Act
        var normalized1 = normalizer.Normalize(DatabaseObjectType.View, definition1);
        var normalized2 = normalizer.Normalize(DatabaseObjectType.View, definition2);

        // Assert
        Assert.NotEqual(normalized1, normalized2);
    }

    [Fact]
    public void Normalize_DifferentOrderByDirection_ShouldDrift()
    {
        // Arrange
        var definition1 = "CREATE OR REPLACE VIEW TEST_VIEW AS\nSELECT * FROM TABLE1 ORDER BY CREATED_DATE ASC;\n";
        var definition2 = "CREATE OR REPLACE VIEW TEST_VIEW AS\nSELECT * FROM TABLE1 ORDER BY CREATED_DATE DESC;\n";

        // Act
        var normalized1 = normalizer.Normalize(DatabaseObjectType.View, definition1);
        var normalized2 = normalizer.Normalize(DatabaseObjectType.View, definition2);

        // Assert
        Assert.NotEqual(normalized1, normalized2);
    }

    [Fact]
    public void Normalize_TableDefinitionChanges_ShouldDrift()
    {
        // Arrange
        var definition1 = "CREATE OR REPLACE TABLE TEST_TABLE (\n  ID NUMBER,\n  NAME VARCHAR\n);\n";
        var definition2 = "CREATE OR REPLACE TABLE TEST_TABLE (\n  ID NUMBER,\n  NAME VARCHAR,\n  CREATED_DATE TIMESTAMP_NTZ\n);\n";

        // Act
        var normalized1 = normalizer.Normalize(DatabaseObjectType.Table, definition1);
        var normalized2 = normalizer.Normalize(DatabaseObjectType.Table, definition2);

        // Assert
        Assert.NotEqual(normalized1, normalized2);
    }

    [Fact]
    public void Normalize_ViewDefinitionChanges_ShouldDrift()
    {
        // Arrange
        var definition1 = "CREATE OR REPLACE VIEW TEST_VIEW AS\nSELECT ID, NAME FROM TABLE1;\n";
        var definition2 = "CREATE OR REPLACE VIEW TEST_VIEW AS\nSELECT ID, NAME, EMAIL FROM TABLE1;\n";

        // Act
        var normalized1 = normalizer.Normalize(DatabaseObjectType.View, definition1);
        var normalized2 = normalizer.Normalize(DatabaseObjectType.View, definition2);

        // Assert
        Assert.NotEqual(normalized1, normalized2);
    }

    [Fact]
    public void Normalize_ProcedureDefinitionChanges_ShouldDrift()
    {
        // Arrange
        var definition1 = "CREATE OR REPLACE PROCEDURE TEST_PROC()\nRETURNS VARCHAR\nAS\nBEGIN\n  RETURN 'OLD';\nEND;\n";
        var definition2 = "CREATE OR REPLACE PROCEDURE TEST_PROC()\nRETURNS VARCHAR\nAS\nBEGIN\n  RETURN 'NEW';\nEND;\n";

        // Act
        var normalized1 = normalizer.Normalize(DatabaseObjectType.Procedure, definition1);
        var normalized2 = normalizer.Normalize(DatabaseObjectType.Procedure, definition2);

        // Assert
        Assert.NotEqual(normalized1, normalized2);
    }

    [Fact]
    public void Normalize_FunctionDefinitionChanges_ShouldDrift()
    {
        // Arrange
        var definition1 = "CREATE OR REPLACE FUNCTION TEST_FUNC(P_VALUE NUMBER)\nRETURNS NUMBER\nAS\nBEGIN\n  RETURN P_VALUE * 2;\nEND;\n";
        var definition2 = "CREATE OR REPLACE FUNCTION TEST_FUNC(P_VALUE NUMBER)\nRETURNS NUMBER\nAS\nBEGIN\n  RETURN P_VALUE * 3;\nEND;\n";

        // Act
        var normalized1 = normalizer.Normalize(DatabaseObjectType.Function, definition1);
        var normalized2 = normalizer.Normalize(DatabaseObjectType.Function, definition2);

        // Assert
        Assert.NotEqual(normalized1, normalized2);
    }

    [Fact]
    public void Normalize_EmptyDefinition_ReturnsEmpty()
    {
        // Arrange
        var definition = "";

        // Act
        var normalized = normalizer.Normalize(DatabaseObjectType.Procedure, definition);

        // Assert
        Assert.Empty(normalized);
    }

    [Fact]
    public void Normalize_WhitespaceOnlyDefinition_ReturnsEmpty()
    {
        // Arrange
        var definition = "   \n\n   \n   ";

        // Act
        var normalized = normalizer.Normalize(DatabaseObjectType.Procedure, definition);

        // Assert
        Assert.Empty(normalized);
    }

    [Fact]
    public void Normalize_VarcharDefaultPrecision_Match()
    {
        // Arrange
        var definition1 = "CREATE OR REPLACE TABLE TEST_TABLE (NAME VARCHAR);\n";
        var definition2 = "CREATE OR REPLACE TABLE TEST_TABLE (NAME VARCHAR(16777216));\n";

        // Act
        var normalized1 = normalizer.Normalize(DatabaseObjectType.Table, definition1);
        var normalized2 = normalizer.Normalize(DatabaseObjectType.Table, definition2);

        // Assert
        Assert.Equal(normalized1, normalized2);
    }

    [Fact]
    public void Normalize_NumberDefaultPrecision_Match()
    {
        // Arrange
        var definition1 = "CREATE OR REPLACE TABLE TEST_TABLE (AMOUNT NUMBER);\n";
        var definition2 = "CREATE OR REPLACE TABLE TEST_TABLE (AMOUNT NUMBER(38,0));\n";

        // Act
        var normalized1 = normalizer.Normalize(DatabaseObjectType.Table, definition1);
        var normalized2 = normalizer.Normalize(DatabaseObjectType.Table, definition2);

        // Assert
        Assert.Equal(normalized1, normalized2);
    }

    [Fact]
    public void Normalize_TrailingWhitespace_Match()
    {
        // Arrange
        var definition1 = "CREATE OR REPLACE PROCEDURE TEST_PROC()\nRETURNS VARCHAR\nAS\nBEGIN\n  RETURN 'TEST';\nEND;\n";
        var definition2 = "CREATE OR REPLACE PROCEDURE TEST_PROC()   \nRETURNS VARCHAR   \nAS   \nBEGIN   \n  RETURN 'TEST';   \nEND;   \n";

        // Act
        var normalized1 = normalizer.Normalize(DatabaseObjectType.Procedure, definition1);
        var normalized2 = normalizer.Normalize(DatabaseObjectType.Procedure, definition2);

        // Assert
        Assert.Equal(normalized1, normalized2);
    }

    [Fact]
    public void Normalize_KeywordCasingDifferences_Match()
    {
        // Arrange
        var definition1 = "CREATE OR REPLACE PROCEDURE TEST_PROC()\nRETURNS VARCHAR\nAS\nBEGIN\n  RETURN 'TEST';\nEND;\n";
        var definition2 = "create or replace procedure TEST_PROC()\nreturns varchar\nas\nbegin\n  return 'TEST';\nend;\n";

        // Act
        var normalized1 = normalizer.Normalize(DatabaseObjectType.Procedure, definition1);
        var normalized2 = normalizer.Normalize(DatabaseObjectType.Procedure, definition2);

        // Assert
        Assert.Equal(normalized1, normalized2);
    }

    [Fact]
    public void Normalize_GitHubAndSnowflakeProcedureFiles_Match()
    {
        // Arrange
        var githubDefinition = File.ReadAllText(GetRepoFilePath("tests", "TestFiles", "github.txt"));
        var snowflakeDefinition = File.ReadAllText(GetRepoFilePath("tests", "TestFiles", "snowflake.txt"));

        // Act
        var normalizedGithub = normalizer.Normalize(DatabaseObjectType.Procedure, githubDefinition);
        var normalizedSnowflake = normalizer.Normalize(DatabaseObjectType.Procedure, snowflakeDefinition);

        // Assert
        Assert.Equal(normalizedGithub, normalizedSnowflake);
    }

    private static string GetRepoFilePath(params string[] relativePathSegments)
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);

        while (current is not null)
        {
            var candidate = Path.Combine([current.FullName, .. relativePathSegments]);
            if (File.Exists(candidate))
            {
                return candidate;
            }

            current = current.Parent;
        }

        throw new FileNotFoundException($"Could not locate file: {Path.Combine(relativePathSegments)}");
    }
}

