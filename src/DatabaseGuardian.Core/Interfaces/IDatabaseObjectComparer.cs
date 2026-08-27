using FluentResults;
using DatabaseGuardian.Core.Models;

namespace DatabaseGuardian.Core.Interfaces;

public interface IDatabaseObjectComparer
{
    Result<ComparisonResult> Compare(ExpectedDatabaseObject expected, ActualDatabaseObject? actual);
}
