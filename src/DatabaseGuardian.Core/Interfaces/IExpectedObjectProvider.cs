using FluentResults;
using DatabaseGuardian.Core.Models;

namespace DatabaseGuardian.Core.Interfaces;

public interface IExpectedObjectProvider
{
    Task<Result<IReadOnlyCollection<ExpectedDatabaseObject>>> GetObjectsAsync(CancellationToken cancellationToken = default);
}
