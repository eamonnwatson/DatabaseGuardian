using FluentResults;
using SnowflakeGuardian.Core.Models;

namespace SnowflakeGuardian.Core.Interfaces;

public interface IDriftDetectionService
{
    Task<Result<IReadOnlyCollection<ComparisonResult>>> CheckAsync(DateTimeOffset sinceDate, CancellationToken cancellationToken = default);
}
