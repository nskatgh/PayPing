using UpiMonitor.Domain.Enums;
using UpiMonitor.Infrastructure.Persistence;

namespace UpiMonitor.UnitTests.Persistence;

public sealed class EnumTextConverterTests
{
    [Theory]
    [InlineData(UserStatus.DeletionPending, "deletion_pending")]
    [InlineData(MessageClassification.NonTransaction, "non_transaction")]
    [InlineData(MessageProcessingStatus.ReviewRequired, "review_required")]
    [InlineData(TransactionEventType.StatusUpdate, "status_update")]
    [InlineData(OutboxStatus.DeadLetter, "dead_letter")]
    [InlineData(DevicePlatform.Ios, "ios")]
    [InlineData(GmailConnectionStatus.ReconnectRequired, "reconnect_required")]
    public void ToStore_uses_spec_snake_case_values<TEnum>(TEnum value, string expected)
        where TEnum : struct, Enum
    {
        Assert.Equal(expected, EnumTextConverter.ToStore(value));
        Assert.Equal(value, EnumTextConverter.FromStore<TEnum>(expected));
    }
}
