using SnowflakeGuardian.Core.Models;

namespace SnowflakeGuardian.Core.Interfaces;

public interface IActualObjectProvider
{
    Task<ActualDatabaseObject?> GetObjectAsync(DatabaseObjectIdentifier identifier, CancellationToken cancellationToken = default);
}
