namespace UpiMonitor.Domain.Enums;

public enum TransactionEventType
{
    Credit = 0,
    Debit = 1,
    Failed = 2,
    Pending = 3,
    Refund = 4,
    Reversal = 5,
    StatusUpdate = 6,
    Unknown = 7
}
