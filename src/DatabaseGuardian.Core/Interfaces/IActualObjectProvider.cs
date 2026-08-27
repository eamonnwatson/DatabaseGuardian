using FluentResults;
using DatabaseGuardian.Core.Models;

namespace DatabaseGuardian.Core.Interfaces;

public interface IActualObjectProvider
{
    Task<Result<IReadOnlyCollection<ActualDatabaseObject>>> GetObjectsAsync(IReadOnlyCollection<DatabaseObjectIdentifier> identifiers, DateTimeOffset sinceDate, bool includeAllDefinitions, CancellationToken cancellationToken = default);
}
