using UpiMonitor.Application.Transactions;

namespace UpiMonitor.UnitTests.Transactions;

public sealed class TransactionCursorTests
{
    [Fact]
    public void Cursor_round_trips_sort_time_and_id()
    {
        var sortAt = new DateTimeOffset(2026, 3, 20, 12, 30, 0, TimeSpan.Zero);
        var id = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee");

        var encoded = TransactionCursor.Encode(sortAt, id);

        Assert.True(TransactionCursor.TryDecode(encoded, out var decodedSortAt, out var decodedId));
        Assert.Equal(sortAt, decodedSortAt);
        Assert.Equal(id, decodedId);
    }

    [Fact]
    public void Invalid_cursor_is_rejected()
    {
        Assert.False(TransactionCursor.TryDecode("not-a-cursor", out _, out _));
        Assert.False(TransactionCursor.TryDecode("", out _, out _));
    }
}
