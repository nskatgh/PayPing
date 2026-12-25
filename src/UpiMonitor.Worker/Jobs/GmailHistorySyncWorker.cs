using Microsoft.Extensions.Options;
using UpiMonitor.Application.Common.Options;
using UpiMonitor.Application.Gmail;

namespace UpiMonitor.Worker.Jobs;

internal sealed class GmailHistorySyncWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IOptions<GmailOptions> _gmailOptions;
    private readonly ILogger<GmailHistorySyncWorker> _logger;

    public GmailHistorySyncWorker(
        IServiceScopeFactory scopeFactory,
        IOptions<GmailOptions> gmailOptions,
        ILogger<GmailHistorySyncWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _gmailOptions = gmailOptions;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var syncService = scope.ServiceProvider.GetRequiredService<IGmailHistorySyncService>();
                var processed = await syncService.ProcessDueJobsAsync(stoppingToken).ConfigureAwait(false);
                if (processed > 0)
                {
                    _logger.LogInformation("Processed {ProcessedCount} Gmail sync jobs.", processed);
                }
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                _logger.LogError(exception, "Gmail history sync failed.");
            }

            var intervalSeconds = _gmailOptions.Value.SyncPollIntervalSeconds <= 0
                ? 15
                : _gmailOptions.Value.SyncPollIntervalSeconds;
            await Task.Delay(TimeSpan.FromSeconds(intervalSeconds), stoppingToken).ConfigureAwait(false);
        }
    }
}
