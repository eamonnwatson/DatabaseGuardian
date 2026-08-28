using DatabaseGuardian.Core.Models;
using FluentResults;

namespace DatabaseGuardian.Core.Interfaces;

public interface IDatabaseObjectComparer
{
    Result<ComparisonResult> Compare(ExpectedDatabaseObject expected, ActualDatabaseObject? actual);
}
