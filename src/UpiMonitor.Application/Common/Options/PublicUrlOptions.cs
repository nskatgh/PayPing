namespace UpiMonitor.Application.Common.Options;

public sealed class PublicUrlOptions
{
    public const string SectionName = "PublicUrls";

    public string ApiBaseUrl { get; set; } = string.Empty;

    public string WebBaseUrl { get; set; } = string.Empty;

    public string PwaBaseUrl { get; set; } = string.Empty;
}
