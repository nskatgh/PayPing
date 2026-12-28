using Microsoft.Extensions.Options;
using UpiMonitor.Application.Common.Options;

namespace UpiMonitor.Infrastructure.Gmail;

internal sealed class GmailQuotaLimiter
{
    private readonly IOptions<GmailOptions> _options;
    private readonly object _gate = new();
    private double _available;
    private long _lastRefillTimestamp;
    private bool _initialized;

    public GmailQuotaLimiter(IOptions<GmailOptions> options)
    {
        _options = options;
    }

    public async Task WaitAsync(int units, CancellationToken cancellationToken)
    {
        if (units <= 0)
        {
            return;
        }

        while (true)
        {
            TimeSpan delay;
            lock (_gate)
            {
                Refill();
                if (_available >= units)
                {
                    _available -= units;
                    return;
                }

                var missing = units - _available;
                var unitsPerSecond = LimitPerMinute / 60d;
                delay = TimeSpan.FromSeconds(Math.Max(missing / unitsPerSecond, 0.05));
            }

            await Task.Delay(delay, cancellationToken).ConfigureAwait(false);
        }
    }

    private void Refill()
    {
        var now = Environment.TickCount64;
        var limit = LimitPerMinute;
        if (!_initialized)
        {
            _available = limit;
            _lastRefillTimestamp = now;
            _initialized = true;
            return;
        }

        var elapsedMs = Math.Max(0, now - _lastRefillTimestamp);
        if (elapsedMs == 0)
        {
            return;
        }

        _available = Math.Min(limit, _available + (limit * (elapsedMs / 60000d)));
        _lastRefillTimestamp = now;
    }

    private int LimitPerMinute
    {
        get
        {
            var configured = _options.Value.QuotaUnitsPerMinute;
            return configured <= 0 ? 4000 : configured;
        }
    }
}
