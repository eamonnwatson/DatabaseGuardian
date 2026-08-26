using FluentResults;
using SnowflakeGuardian.Core.Models;

namespace SnowflakeGuardian.Core.Interfaces;

public interface IDatabaseObjectComparer
{
    Result<ComparisonResult> Compare(ExpectedDatabaseObject expected, ActualDatabaseObject? actual);
}
