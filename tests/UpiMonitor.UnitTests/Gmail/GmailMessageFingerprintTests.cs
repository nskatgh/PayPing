using UpiMonitor.Application.Gmail;

namespace UpiMonitor.UnitTests.Gmail;

public sealed class GmailMessageFingerprintTests
{
    [Fact]
    public void SenderDomain_extracts_domain_from_mailbox_header()
    {
        Assert.Equal("hdfcbank.example", GmailMessageFingerprint.SenderDomain("HDFC <alerts@hdfcbank.example>"));
        Assert.Null(GmailMessageFingerprint.SenderDomain("no-domain"));
    }

    [Fact]
    public void Hash_is_stable_and_omits_blank_subjects()
    {
        Assert.Equal(GmailMessageFingerprint.Hash("UPI credit"), GmailMessageFingerprint.Hash(" UPI credit "));
        Assert.Null(GmailMessageFingerprint.Hash(" "));
    }
}
