namespace UpiMonitor.Domain.Enums;

public enum OutboxStatus
{
    Pending = 0,
    Processing = 1,
    Sent = 2,
    Retry = 3,
    DeadLetter = 4,
    Cancelled = 5
}
