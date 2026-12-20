namespace UpiMonitor.Application.Common.Options;

public sealed class GmailOptions
{
    public const string SectionName = "Gmail";

    public int LookbackDays { get; set; } = 30;
}
