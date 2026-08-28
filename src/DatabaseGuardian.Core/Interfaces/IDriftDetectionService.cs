using DatabaseGuardian.Core.Models;
using FluentResults;

namespace DatabaseGuardian.Core.Interfaces;

public interface IDriftDetectionService
{
    Task<Result<IReadOnlyCollection<ComparisonResult>>> CheckAsync(DateTimeOffset sinceDate, CancellationToken cancellationToken = default);
}
