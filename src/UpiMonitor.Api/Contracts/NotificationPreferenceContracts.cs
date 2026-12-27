namespace UpiMonitor.Api.Contracts;

public sealed record NotificationPreferenceResponse(
    bool NotifyCredits,
    bool NotifyDebits,
    bool NotifyStatusUpdates);

public sealed record NotificationPreferenceUpdateRequest(
    bool NotifyCredits,
    bool NotifyDebits,
    bool NotifyStatusUpdates);
