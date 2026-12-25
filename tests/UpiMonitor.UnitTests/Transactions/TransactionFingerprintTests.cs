using UpiMonitor.Application.Transactions;
using UpiMonitor.Domain.Enums;

namespace UpiMonitor.UnitTests.Transactions;

public sealed class TransactionFingerprintTests
{
    [Fact]
    public void Fingerprint_is_stable_for_the_same_event_identity()
    {
        var sourceId = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee");
        var at = new DateTimeOffset(2026, 3, 20, 0, 0, 0, TimeSpan.Zero);

        var first = TransactionFingerprint.Create(sourceId, TransactionEventType.Credit, 86.00m, "607849761732", at);
        var second = TransactionFingerprint.Create(sourceId, TransactionEventType.Credit, 86.00m, "607849761732", at);

        Assert.Equal(first, second);
        Assert.NotEqual(
            first,
            TransactionFingerprint.Create(sourceId, TransactionEventType.Debit, 86.00m, "607849761732", at));
    }
}
