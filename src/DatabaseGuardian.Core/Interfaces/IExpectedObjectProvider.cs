using DatabaseGuardian.Core.Models;
using FluentResults;

namespace DatabaseGuardian.Core.Interfaces;

public interface IExpectedObjectProvider
{
    Task<Result<IReadOnlyCollection<ExpectedDatabaseObject>>> GetObjectsAsync(CancellationToken cancellationToken = default);
}
