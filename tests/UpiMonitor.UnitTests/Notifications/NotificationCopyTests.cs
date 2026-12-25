using UpiMonitor.Application.Notifications;
using UpiMonitor.Domain.Enums;

namespace UpiMonitor.UnitTests.Notifications;

public sealed class NotificationCopyTests
{
    [Fact]
    public void Credit_copy_includes_detected_amount_without_sensitive_fields()
    {
        var type = NotificationCopy.TypeFor(TransactionEventType.Credit, TransactionDirection.Credit);
        var body = NotificationCopy.BodyFor(type, 1250m);

        Assert.Equal("upi_credit_detected", type);
        Assert.Equal("UPI credit detected — ₹1,250", body);
        Assert.DoesNotContain("@", body, StringComparison.Ordinal);
        Assert.DoesNotContain("Payment received", body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Refund_and_failed_copy_match_spec_wording()
    {
        Assert.Equal("UPI refund or reversal detected", NotificationCopy.BodyFor("upi_refund_or_reversal", 86m));
        Assert.Equal("UPI transaction marked failed", NotificationCopy.BodyFor("upi_failed", 86m));
    }
}
