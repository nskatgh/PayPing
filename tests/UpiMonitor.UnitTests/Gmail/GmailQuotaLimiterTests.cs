using Microsoft.Extensions.Options;
using UpiMonitor.Application.Common.Options;
using UpiMonitor.Infrastructure.Gmail;

namespace UpiMonitor.UnitTests.Gmail;

public sealed class GmailQuotaLimiterTests
{
    [Fact]
    public async Task WaitAsync_delays_when_the_minute_budget_is_exhausted()
    {
        var limiter = new GmailQuotaLimiter(Options.Create(new GmailOptions { QuotaUnitsPerMinute = 60 }));
        await limiter.WaitAsync(60, CancellationToken.None);

        var started = DateTime.UtcNow;
        await limiter.WaitAsync(20, CancellationToken.None);
        var elapsed = DateTime.UtcNow - started;

        Assert.True(elapsed >= TimeSpan.FromMilliseconds(150));
    }
}
