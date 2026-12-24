namespace UpiMonitor.Application.Abstractions;

public interface IClock
{
    DateTimeOffset UtcNow { get; }
}
