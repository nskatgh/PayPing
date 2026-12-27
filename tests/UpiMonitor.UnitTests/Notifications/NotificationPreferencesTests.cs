using UpiMonitor.Application.Notifications;

namespace UpiMonitor.UnitTests.Notifications;

public sealed class NotificationPreferencesTests
{
    [Theory]
    [InlineData("upi_credit_detected", true, false, false, true)]
    [InlineData("upi_debit_detected", false, true, false, true)]
    [InlineData("upi_failed", false, false, true, true)]
    [InlineData("upi_refund_or_reversal", false, false, false, false)]
    [InlineData("upi_credit_detected", false, true, true, false)]
    public void Allows_respects_category_toggles(
        string notificationType,
        bool credits,
        bool debits,
        bool statusUpdates,
        bool expected)
    {
        var preferences = new NotificationPreferences(credits, debits, statusUpdates);

        Assert.Equal(expected, preferences.Allows(notificationType));
    }
}
