namespace UpiMonitor.Domain.Enums;

public enum MessageProcessingStatus
{
    Received = 0,
    Parsed = 1,
    Ignored = 2,
    Failed = 3,
    ReviewRequired = 4
}
