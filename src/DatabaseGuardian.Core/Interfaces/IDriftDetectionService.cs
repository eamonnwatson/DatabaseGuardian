using FluentResults;
using DatabaseGuardian.Core.Models;

namespace DatabaseGuardian.Core.Interfaces;

public interface IDriftDetectionService
{
    Task<Result<IReadOnlyCollection<ComparisonResult>>> CheckAsync(DateTimeOffset sinceDate, CancellationToken cancellationToken = default);
}
