namespace UpiMonitor.Application.Common.Options;

public sealed class DeletionOptions
{
    public const string SectionName = "Deletion";

    public int PollIntervalSeconds { get; set; } = 15;
}
