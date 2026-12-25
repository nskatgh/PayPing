using System.Globalization;
using UpiMonitor.Domain.Enums;

namespace UpiMonitor.Application.Notifications;

public static class NotificationCopy
{
    public const string PayloadVersion = "1";
    public const string Title = "PayPing";

    public static string TypeFor(TransactionEventType eventType, TransactionDirection direction)
    {
        return eventType switch
        {
            TransactionEventType.Credit => "upi_credit_detected",
            TransactionEventType.Debit => "upi_debit_detected",
            TransactionEventType.Failed => "upi_failed",
            TransactionEventType.Refund or TransactionEventType.Reversal => "upi_refund_or_reversal",
            TransactionEventType.Pending => "upi_pending",
            _ => direction == TransactionDirection.Credit
                ? "upi_credit_detected"
                : direction == TransactionDirection.Debit
                    ? "upi_debit_detected"
                    : "upi_status_update"
        };
    }

    public static string BodyFor(string notificationType, decimal? amount)
    {
        var formattedAmount = amount is null
            ? null
            : "₹" + amount.Value.ToString("#,##0.##", CultureInfo.InvariantCulture);

        return notificationType switch
        {
            "upi_credit_detected" when formattedAmount is not null => $"UPI credit detected — {formattedAmount}",
            "upi_credit_detected" => "UPI credit detected",
            "upi_debit_detected" when formattedAmount is not null => $"UPI debit detected — {formattedAmount}",
            "upi_debit_detected" => "UPI debit detected",
            "upi_failed" => "UPI transaction marked failed",
            "upi_refund_or_reversal" => "UPI refund or reversal detected",
            "upi_pending" => "UPI transaction marked pending",
            _ => "UPI transaction detected from bank email"
        };
    }
}
