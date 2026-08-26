using FluentResults;
using SnowflakeGuardian.Core.Models;

namespace SnowflakeGuardian.Core.Interfaces;

public interface IDriftDetectionService
{
    Task<Result<IReadOnlyCollection<ComparisonResult>>> CheckAsync(CancellationToken cancellationToken = default);
}
