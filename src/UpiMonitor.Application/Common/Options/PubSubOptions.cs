namespace UpiMonitor.Application.Common.Options;

public sealed class PubSubOptions
{
    public const string SectionName = "PubSub";

    public string Audience { get; set; } = string.Empty;

    public string PushServiceAccountEmail { get; set; } = string.Empty;

    public string Subscription { get; set; } = string.Empty;
}
