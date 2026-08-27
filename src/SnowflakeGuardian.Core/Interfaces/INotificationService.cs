using SnowflakeGuardian.Core.Models;

namespace SnowflakeGuardian.Core.Interfaces;

public interface INotificationService
{
    Task SendSummaryAsync(IReadOnlyCollection<ComparisonResult> results, DateTimeOffset sinceDate, CancellationToken cancellationToken = default);
}
