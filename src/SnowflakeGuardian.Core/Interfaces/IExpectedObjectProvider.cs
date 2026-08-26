using FluentResults;
using SnowflakeGuardian.Core.Models;

namespace SnowflakeGuardian.Core.Interfaces;

public interface IExpectedObjectProvider
{
    Task<Result<IReadOnlyCollection<ExpectedDatabaseObject>>> GetObjectsAsync(CancellationToken cancellationToken = default);
}
