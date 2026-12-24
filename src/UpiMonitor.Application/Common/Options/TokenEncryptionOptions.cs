namespace UpiMonitor.Application.Common.Options;

public sealed class TokenEncryptionOptions
{
    public const string SectionName = "TokenEncryption";

    public string MasterKey { get; set; } = string.Empty;

    public string MasterKeyPath { get; set; } = string.Empty;

    public string KeyVersion { get; set; } = "v1";
}
