using Microsoft.Extensions.Options;
using UpiMonitor.Application.Common.Options;
using UpiMonitor.Application.Notifications;

namespace UpiMonitor.Worker.Jobs;

internal sealed class NotificationDispatchWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IOptions<NotificationOptions> _options;
    private readonly ILogger<NotificationDispatchWorker> _logger;

    public NotificationDispatchWorker(
        IServiceScopeFactory scopeFactory,
        IOptions<NotificationOptions> options,
        ILogger<NotificationDispatchWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _options = options;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var dispatcher = scope.ServiceProvider.GetRequiredService<INotificationDispatchService>();
                var processed = await dispatcher.ProcessDueAsync(stoppingToken).ConfigureAwait(false);
                if (processed > 0)
                {
                    _logger.LogInformation("Processed {ProcessedCount} notification outbox items.", processed);
                }
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                _logger.LogError(exception, "Notification dispatch failed.");
            }

            var intervalSeconds = _options.Value.PollIntervalSeconds <= 0 ? 10 : _options.Value.PollIntervalSeconds;
            await Task.Delay(TimeSpan.FromSeconds(intervalSeconds), stoppingToken).ConfigureAwait(false);
        }
    }
}
