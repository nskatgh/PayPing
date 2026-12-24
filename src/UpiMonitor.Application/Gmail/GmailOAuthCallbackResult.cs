namespace UpiMonitor.Application.Gmail;

public sealed record GmailOAuthCallbackResult(bool Succeeded, string Message)
{
    public static GmailOAuthCallbackResult Success() =>
        new(true, "Gmail is connected. You can return to PayPing.");

    public static GmailOAuthCallbackResult Failure(string message) =>
        new(false, message);
}
