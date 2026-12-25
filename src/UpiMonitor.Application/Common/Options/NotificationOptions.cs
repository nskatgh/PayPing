namespace UpiMonitor.Application.Common.Options;

public sealed class NotificationOptions
{
    public const string SectionName = "Notifications";

    public int PollIntervalSeconds { get; set; } = 10;

    public int LeaseSeconds { get; set; } = 60;

    public int MaxAttempts { get; set; } = 8;

    public int RetryDelaySeconds { get; set; } = 30;
}
