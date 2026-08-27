using DatabaseGuardian.Core.Models;

namespace DatabaseGuardian.Core.Interfaces;

public interface INotificationService
{
    Task SendSummaryAsync(IReadOnlyCollection<ComparisonResult> results, DateTimeOffset sinceDate, CancellationToken cancellationToken = default);
}
