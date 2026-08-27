namespace SnowflakeGuardian.Notification.Options;

public sealed record class NotificationOptions
{
    public bool Enabled { get; init; } = true;

    public string SmtpHost { get; init; } = string.Empty;

    public int SmtpPort { get; init; } = 587;

    public bool EnableSsl { get; init; } = true;

    public string? SmtpUsername { get; init; }

    public string? SmtpPassword { get; init; }

    public string FromAddress { get; init; } = string.Empty;

    public string FromDisplayName { get; init; } = "SnowflakeGuardian";

    public IReadOnlyCollection<string> ToAddresses { get; init; } = [];

    public string SubjectPrefix { get; init; } = "SnowflakeGuardian Drift Report";

    public int MaxChangePreviewLength { get; init; } = 1200;
}
