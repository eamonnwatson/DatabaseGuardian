using DatabaseGuardian.Core.Enums;
using DatabaseGuardian.Core.Interfaces;
using DatabaseGuardian.Core.Models;
using DatabaseGuardian.Notification.Options;
using FluentEmail.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System.Net;
using System.Text;

namespace DatabaseGuardian.Notification;

internal sealed class EmailNotificationService(IServiceScopeFactory scopeFactory, IOptions<NotificationOptions> options, ILogger<EmailNotificationService> logger) : INotificationService
{
    private readonly IServiceScopeFactory scopeFactory = scopeFactory ?? throw new ArgumentNullException(nameof(scopeFactory));
    private readonly NotificationOptions notificationOptions = options?.Value ?? throw new ArgumentNullException(nameof(options));
    private readonly ILogger<EmailNotificationService> logger = logger;

    public async Task SendSummaryAsync(IReadOnlyCollection<ComparisonResult> results, DateTimeOffset sinceDate, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(results);

        if (!notificationOptions.Enabled)
        {
            logger.LogInformation("Notification service is disabled. Skipping email notification.");
            return;
        }

        if (!IsConfigured())
        {
            logger.LogWarning("Notification service is not fully configured. Skipping email notification.");
            return;
        }

        var toAddresses = notificationOptions.ToAddresses.Where(address => !string.IsNullOrWhiteSpace(address)).Select(address => address.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();

        if (toAddresses.Length == 0)
        {
            logger.LogWarning("Notification recipients are empty. Skipping email notification.");
            return;
        }

        var matched = results.Count(result => result.Status is ComparisonStatus.Match);
        var notChecked = results.Count(result => result.Status is ComparisonStatus.NotChecked);
        var drifted = results.Count(result => result.Status is ComparisonStatus.Modified or ComparisonStatus.Missing or ComparisonStatus.Unexpected);
        var errored = results.Count(result => result.Status is ComparisonStatus.Error);
        var driftedResults = results.Where(result => result.Status is ComparisonStatus.Modified or ComparisonStatus.Missing or ComparisonStatus.Unexpected).ToArray();

        var subject = $"{notificationOptions.SubjectPrefix} - Drifted: {drifted}, Errors: {errored}, Total: {results.Count}";
        var htmlBody = BuildHtmlBody(results.Count, matched, notChecked, drifted, errored, driftedResults, sinceDate);

        cancellationToken.ThrowIfCancellationRequested();

        using var scope = scopeFactory.CreateScope();
        var fluentEmailFactory = scope.ServiceProvider.GetRequiredService<IFluentEmailFactory>();

        var email = fluentEmailFactory
            .Create()
            .SetFrom(notificationOptions.FromAddress)
            .Subject(subject)
            .Body(htmlBody, true);

        foreach (var toAddress in toAddresses)
            email.To(toAddress);

        var sendResponse = await email.SendAsync(cancellationToken).ConfigureAwait(false);

        if (!sendResponse.Successful)
        {
            logger.LogError("Failed to send notification email: {Errors}", string.Join("; ", sendResponse.ErrorMessages));
            return;
        }

        logger.LogInformation("Notification email sent to {RecipientCount} recipient(s).", toAddresses.Length);
    }

    private bool IsConfigured() =>
        !string.IsNullOrWhiteSpace(notificationOptions.SmtpHost) &&
        !string.IsNullOrWhiteSpace(notificationOptions.FromAddress);

    private string BuildHtmlBody(int total, int matched, int notChecked, int drifted, int errored, IReadOnlyCollection<ComparisonResult> driftedResults, DateTimeOffset sinceDate)
    {
        var builder = new StringBuilder();

        builder.Append("<html><body style='font-family:Segoe UI, Arial, sans-serif;font-size:14px;color:#1f2937;'>");
        builder.Append("<h2 style='margin-bottom:8px;'>Snowflake Drift Detection Report</h2>");
        builder.Append($"<p style='margin-top:0;'>Generated: {WebUtility.HtmlEncode(DateTimeOffset.UtcNow.ToString("yyyy-MM-dd HH:mm:ss 'UTC'"))}<br/>Since: {WebUtility.HtmlEncode(sinceDate.ToString("yyyy-MM-dd HH:mm:ss zzz"))}</p>");

        builder.Append("<h3 style='margin-bottom:6px;'>Summary</h3>");
        builder.Append("<table role='presentation' cellpadding='0' cellspacing='0' style='border-collapse:collapse;min-width:520px;'>");
        builder.Append("<tr><td style='padding:8px 12px;border:1px solid #d1d5db;background:#f3f4f6;font-weight:600;'>Total</td><td style='padding:8px 12px;border:1px solid #d1d5db;'>");
        builder.Append(WebUtility.HtmlEncode(total.ToString()));
        builder.Append("</td></tr>");
        builder.Append("<tr><td style='padding:8px 12px;border:1px solid #d1d5db;background:#f9fafb;font-weight:600;'>Matched</td><td style='padding:8px 12px;border:1px solid #d1d5db;'>");
        builder.Append(WebUtility.HtmlEncode(matched.ToString()));
        builder.Append("</td></tr>");
        builder.Append("<tr><td style='padding:8px 12px;border:1px solid #d1d5db;background:#f9fafb;font-weight:600;'>Not Checked</td><td style='padding:8px 12px;border:1px solid #d1d5db;'>");
        builder.Append(WebUtility.HtmlEncode(notChecked.ToString()));
        builder.Append("</td></tr>");
        builder.Append("<tr><td style='padding:8px 12px;border:1px solid #d1d5db;background:#fff7ed;font-weight:600;'>Drifted</td><td style='padding:8px 12px;border:1px solid #d1d5db;'>");
        builder.Append(WebUtility.HtmlEncode(drifted.ToString()));
        builder.Append("</td></tr>");
        builder.Append("<tr><td style='padding:8px 12px;border:1px solid #d1d5db;background:#fef2f2;font-weight:600;'>Errored</td><td style='padding:8px 12px;border:1px solid #d1d5db;'>");
        builder.Append(WebUtility.HtmlEncode(errored.ToString()));
        builder.Append("</td></tr>");
        builder.Append("</table>");

        builder.Append("<h3 style='margin-top:20px;margin-bottom:6px;'>Drifted Objects</h3>");

        if (driftedResults.Count == 0)
        {
            builder.Append("<p>No drifted objects detected.</p>");
            builder.Append("</body></html>");
            return builder.ToString();
        }

        builder.Append("<table role='presentation' cellpadding='0' cellspacing='0' style='border-collapse:collapse;width:100%;max-width:1200px;'>");
        builder.Append("<tr>");
        builder.Append("<th align='left' style='padding:8px;border:1px solid #d1d5db;background:#f3f4f6;'>Object</th>");
        builder.Append("<th align='left' style='padding:8px;border:1px solid #d1d5db;background:#f3f4f6;'>Status</th>");
        builder.Append("<th align='left' style='padding:8px;border:1px solid #d1d5db;background:#f3f4f6;'>Changed By</th>");
        builder.Append("<th align='left' style='padding:8px;border:1px solid #d1d5db;background:#f3f4f6;'>Changed When</th>");
        builder.Append("</tr>");

        foreach (var item in driftedResults.OrderBy(result => result.Identifier.Database).ThenBy(result => result.Identifier.Schema).ThenBy(result => result.Identifier.Name))
        {
            var changedBy = string.IsNullOrWhiteSpace(item.LastAlteredBy) ? "Unknown" : item.LastAlteredBy;
            var changedWhen = item.LastAltered?.ToString("yyyy-MM-dd HH:mm:ss zzz") ?? "Unknown";
            var changeContent = BuildChangeContent(item);

            builder.Append("<tr>");
            builder.Append($"<td style='padding:8px;border:1px solid #d1d5db;vertical-align:top;'><strong>{WebUtility.HtmlEncode(item.Identifier.FullyQualifiedName)}</strong><br/><span style='color:#6b7280;'>{WebUtility.HtmlEncode(item.Identifier.Type.ToString())}</span></td>");
            builder.Append($"<td style='padding:8px;border:1px solid #d1d5db;vertical-align:top;'>{WebUtility.HtmlEncode(item.Status.ToString())}</td>");
            builder.Append($"<td style='padding:8px;border:1px solid #d1d5db;vertical-align:top;'>{WebUtility.HtmlEncode(changedBy)}</td>");
            builder.Append($"<td style='padding:8px;border:1px solid #d1d5db;vertical-align:top;'>{WebUtility.HtmlEncode(changedWhen)}</td>");
            builder.Append("</tr>");
            builder.Append($"<tr><td colspan='4' style='padding:8px;border:1px solid #d1d5db;border-top:none;vertical-align:top;background:#fcfcfd;'>{changeContent}</td></tr>");
        }

        builder.Append("</table>");
        builder.Append("</body></html>");
        return builder.ToString();
    }

    private string BuildChangeContent(ComparisonResult result)
    {
        if (result.Status is ComparisonStatus.Modified)
        {
            if (result.DiffModel is null)
                return "<div style='font-family:Consolas, Courier New, monospace;white-space:pre-wrap;'>No detailed change information available.</div>";

            return BuildHtmlDiffTable(result.DiffModel);
        }

        var description = result.Status switch
        {
            ComparisonStatus.Missing => "Object is missing in Snowflake.",
            ComparisonStatus.Unexpected => "Object exists in Snowflake but not in source.",
            _ => result.ErrorMessage
        };

        if (string.IsNullOrWhiteSpace(description))
            description = "No detailed change information available.";

        var trimmed = description.Trim();

        if (trimmed.Length > notificationOptions.MaxChangePreviewLength)
            trimmed = $"{trimmed[..notificationOptions.MaxChangePreviewLength]} ... [truncated]";

        return $"<div style='font-family:Consolas, Courier New, monospace;white-space:pre-wrap;'>{WebUtility.HtmlEncode(trimmed)}</div>";
    }

    private static string BuildHtmlDiffTable(DefinitionDiff diff)
    {
        var rowCount = Math.Max(diff.OldLines.Count, diff.NewLines.Count);

        if (rowCount is 0)
            return "<div style='font-family:Consolas, Courier New, monospace;'>No differences.</div>";

        var imaginaryLine = new DefinitionDiffPiece(string.Empty, DiffChangeType.Imaginary, null, []);
        var rowsBuilder = new StringBuilder();

        for (var index = 0; index < rowCount; index++)
        {
            var left = index < diff.OldLines.Count ? diff.OldLines[index] : imaginaryLine;
            var right = index < diff.NewLines.Count ? diff.NewLines[index] : imaginaryLine;

            if (!IsChangedRow(left, right))
                continue;

            rowsBuilder.Append("<tr>");
            rowsBuilder.Append($"<td style='padding:4px 6px;border:1px solid #e5e7eb;background:{GetLineNumberBackground(left.Type)};color:#6b7280;vertical-align:top;'>{FormatLineNumber(left.Position)}</td>");
            rowsBuilder.Append($"<td style='padding:4px 6px;border:1px solid #e5e7eb;background:{GetLineBackground(left.Type, true)};white-space:pre-wrap;word-break:break-word;vertical-align:top;'>{FormatLine(left)}</td>");
            rowsBuilder.Append($"<td style='padding:4px 6px;border:1px solid #e5e7eb;background:{GetLineNumberBackground(right.Type)};color:#6b7280;vertical-align:top;'>{FormatLineNumber(right.Position)}</td>");
            rowsBuilder.Append($"<td style='padding:4px 6px;border:1px solid #e5e7eb;background:{GetLineBackground(right.Type, false)};white-space:pre-wrap;word-break:break-word;vertical-align:top;'>{FormatLine(right)}</td>");
            rowsBuilder.Append("</tr>");
        }

        if (rowsBuilder.Length is 0)
            return "<div style='font-family:Consolas, Courier New, monospace;'>No differences.</div>";

        var builder = new StringBuilder();
        builder.Append("<table role='presentation' cellpadding='0' cellspacing='0' style='border-collapse:collapse;width:100%;min-width:640px;font-family:Consolas, Courier New, monospace;font-size:12px;'>");
        builder.Append("<tr>");
        builder.Append("<th align='left' style='padding:6px;border:1px solid #d1d5db;background:#f3f4f6;width:40px;'>#</th>");
        builder.Append("<th align='left' style='padding:6px;border:1px solid #d1d5db;background:#f3f4f6;'>Expected</th>");
        builder.Append("<th align='left' style='padding:6px;border:1px solid #d1d5db;background:#f3f4f6;width:40px;'>#</th>");
        builder.Append("<th align='left' style='padding:6px;border:1px solid #d1d5db;background:#f3f4f6;'>Actual</th>");
        builder.Append("</tr>");
        builder.Append(rowsBuilder);
        builder.Append("</table>");
        return builder.ToString();
    }

    private static bool IsChangedRow(DefinitionDiffPiece left, DefinitionDiffPiece right) =>
        left.Type is not DiffChangeType.Unchanged || right.Type is not DiffChangeType.Unchanged;

    private static string GetLineBackground(DiffChangeType changeType, bool isLeftSide) =>
        changeType switch
        {
            DiffChangeType.Inserted when !isLeftSide => "#ecfdf3",
            DiffChangeType.Deleted when isLeftSide => "#fef2f2",
            DiffChangeType.Modified => "#fff7ed",
            DiffChangeType.Imaginary => "#f9fafb",
            _ => "#ffffff"
        };

    private static string GetLineNumberBackground(DiffChangeType changeType) =>
        changeType switch
        {
            DiffChangeType.Inserted => "#dcfce7",
            DiffChangeType.Deleted => "#fee2e2",
            DiffChangeType.Modified => "#ffedd5",
            DiffChangeType.Imaginary => "#f3f4f6",
            _ => "#f9fafb"
        };

    private static string FormatLineNumber(int? position) =>
        position is null or <= 0 ? "&nbsp;" : position.Value.ToString();

    private static string FormatLine(DefinitionDiffPiece piece)
    {
        if (piece.Type is DiffChangeType.Imaginary)
            return "&nbsp;";

        if (piece.Type is DiffChangeType.Modified && piece.SubPieces is { Count: > 0 })
            return string.Concat(piece.SubPieces.Select(FormatSubPiece));

        var encoded = WebUtility.HtmlEncode(piece.Text ?? string.Empty);
        return string.IsNullOrEmpty(encoded) ? "&nbsp;" : encoded;
    }

    private static string FormatSubPiece(DefinitionDiffPiece piece)
    {
        var encoded = WebUtility.HtmlEncode(piece.Text ?? string.Empty);
        if (string.IsNullOrEmpty(encoded))
            encoded = "&nbsp;";

        return piece.Type switch
        {
            DiffChangeType.Inserted => $"<span style='background:#bbf7d0;'>{encoded}</span>",
            DiffChangeType.Deleted => $"<span style='background:#fecaca;text-decoration:line-through;'>{encoded}</span>",
            _ => encoded
        };
    }
}
