using SnowflakeGuardian.Core.Models;

namespace SnowflakeGuardian.Core.Interfaces;

public interface IExpectedObjectProvider
{
    Task<IReadOnlyCollection<ExpectedDatabaseObject>> GetObjectsAsync(CancellationToken cancellationToken = default);
}
