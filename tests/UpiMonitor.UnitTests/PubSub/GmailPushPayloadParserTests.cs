using System.Text;
using UpiMonitor.Application.PubSub;

namespace UpiMonitor.UnitTests.PubSub;

public sealed class GmailPushPayloadParserTests
{
    [Fact]
    public void TryParse_reads_base64url_gmail_notification()
    {
        var body = CreateBody("gmail-user@example.com", "9876543210");

        var parsed = GmailPushPayloadParser.TryParse(
            body,
            "projects/cimmple-upi-monitor/subscriptions/gmail-watch-push",
            out var notification);

        Assert.True(parsed);
        Assert.Equal("gmail-user@example.com", notification?.EmailAddress);
        Assert.Equal("9876543210", notification?.HistoryId);
    }

    [Fact]
    public void TryParse_rejects_wrong_subscription()
    {
        var body = CreateBody("gmail-user@example.com", "1");

        var parsed = GmailPushPayloadParser.TryParse(
            body,
            "projects/cimmple-upi-monitor/subscriptions/other",
            out var notification);

        Assert.False(parsed);
        Assert.Null(notification);
    }

    private static string CreateBody(string email, string historyId)
    {
        var json = $"{{\"emailAddress\":\"{email}\",\"historyId\":\"{historyId}\"}}";
        var data = Convert.ToBase64String(Encoding.UTF8.GetBytes(json)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        return "{\"message\":{\"data\":\"" + data + "\",\"messageId\":\"1\"},\"subscription\":\"projects/cimmple-upi-monitor/subscriptions/gmail-watch-push\"}";
    }
}
