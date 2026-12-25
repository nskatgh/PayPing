using Microsoft.Extensions.Options;
using UpiMonitor.Application.Common.Options;
using UpiMonitor.Application.Gmail;

namespace UpiMonitor.Worker.Jobs;

internal sealed class GmailReconciliationWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IOptions<GmailOptions> _gmailOptions;
    private readonly ILogger<GmailReconciliationWorker> _logger;

    public GmailReconciliationWorker(
        IServiceScopeFactory scopeFactory,
        IOptions<GmailOptions> gmailOptions,
        ILogger<GmailReconciliationWorker> logger)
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
                var enqueued = await syncService.EnqueueReconciliationJobsAsync(stoppingToken).ConfigureAwait(false);
                if (enqueued > 0)
                {
                    _logger.LogInformation("Enqueued {EnqueuedCount} Gmail reconciliation jobs.", enqueued);
                }
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                _logger.LogError(exception, "Gmail reconciliation failed.");
            }

            var intervalMinutes = _gmailOptions.Value.ReconciliationIntervalMinutes <= 0
                ? 30
                : _gmailOptions.Value.ReconciliationIntervalMinutes;
            await Task.Delay(TimeSpan.FromMinutes(intervalMinutes), stoppingToken).ConfigureAwait(false);
        }
    }
}
