namespace UpiMonitor.Api.Contracts;

public sealed record DeviceRegistrationRequest(
    string? Platform,
    string? FcmToken,
    string? AppVersion);

public sealed record DeviceResponse(
    Guid Id,
    string Platform,
    string? AppVersion,
    string Status,
    DateTimeOffset LastSeenAt);
