using UpiMonitor.Application.Abstractions;

namespace UpiMonitor.Infrastructure.Time;

internal sealed class SystemClock : IClock
{
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
}
