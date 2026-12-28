namespace UpiMonitor.Application.Common.Options;

public sealed class GmailOptions
{
    public const string SectionName = "Gmail";

    public int LookbackDays { get; set; } = 30;

    public string WatchTopic { get; set; } = "projects/cimmple-upi-monitor/topics/gmail-watch";

    public int WatchRenewalLeadHours { get; set; } = 24;

    public int WatchRenewalIntervalMinutes { get; set; } = 60;

    public int SyncPollIntervalSeconds { get; set; } = 15;

    public int SyncLeaseSeconds { get; set; } = 900;

    public int SyncRetryDelaySeconds { get; set; } = 60;

    public int QuotaUnitsPerMinute { get; set; } = 4000;

    public int ReconciliationIntervalMinutes { get; set; } = 30;

    public bool AllowForwardedBankMail { get; set; }
}
