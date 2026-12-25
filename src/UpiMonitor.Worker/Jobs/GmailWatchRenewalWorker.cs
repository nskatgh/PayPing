using Microsoft.Extensions.Options;
using UpiMonitor.Application.Common.Options;
using UpiMonitor.Application.Gmail;

namespace UpiMonitor.Worker.Jobs;

internal sealed class GmailWatchRenewalWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IOptions<GmailOptions> _gmailOptions;
    private readonly ILogger<GmailWatchRenewalWorker> _logger;

    public GmailWatchRenewalWorker(
        IServiceScopeFactory scopeFactory,
        IOptions<GmailOptions> gmailOptions,
        ILogger<GmailWatchRenewalWorker> logger)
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
                var watchService = scope.ServiceProvider.GetRequiredService<IGmailWatchService>();
                var renewed = await watchService.RenewDueWatchesAsync(stoppingToken).ConfigureAwait(false);
                if (renewed > 0)
                {
                    _logger.LogInformation("Renewed {RenewedCount} Gmail watches.", renewed);
                }
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                _logger.LogError(exception, "Gmail watch renewal failed.");
            }

            var intervalMinutes = _gmailOptions.Value.WatchRenewalIntervalMinutes <= 0
                ? 60
                : _gmailOptions.Value.WatchRenewalIntervalMinutes;
            await Task.Delay(TimeSpan.FromMinutes(intervalMinutes), stoppingToken).ConfigureAwait(false);
        }
    }
}
