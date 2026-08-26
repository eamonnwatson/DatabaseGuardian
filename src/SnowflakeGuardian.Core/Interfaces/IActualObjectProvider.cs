using FluentResults;
using SnowflakeGuardian.Core.Models;

namespace SnowflakeGuardian.Core.Interfaces;

public interface IActualObjectProvider
{
    Task<Result<IReadOnlyCollection<ActualDatabaseObject>>> GetObjectsAsync(IReadOnlyCollection<DatabaseObjectIdentifier> identifiers, DateTimeOffset sinceDate, bool includeAllDefinitions, CancellationToken cancellationToken = default);
}
