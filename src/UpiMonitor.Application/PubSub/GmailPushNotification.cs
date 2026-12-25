namespace UpiMonitor.Application.PubSub;

public sealed record GmailPushNotification(string EmailAddress, string HistoryId);
