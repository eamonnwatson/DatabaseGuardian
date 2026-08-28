using DatabaseGuardian.Core.Models;
using FluentResults;

namespace DatabaseGuardian.Core.Interfaces;

public interface IActualObjectProvider
{
    Task<Result<IReadOnlyCollection<ActualDatabaseObject>>> GetObjectsAsync(IReadOnlyCollection<DatabaseObjectIdentifier> identifiers, DateTimeOffset sinceDate, bool includeAllDefinitions, CancellationToken cancellationToken = default);
}
