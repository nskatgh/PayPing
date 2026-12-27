using Microsoft.Extensions.Options;
using UpiMonitor.Application.Auth;
using UpiMonitor.Application.Common.Options;

namespace UpiMonitor.Worker.Jobs;

internal sealed class AccountDeletionWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IOptions<DeletionOptions> _options;
    private readonly ILogger<AccountDeletionWorker> _logger;

    public AccountDeletionWorker(
        IServiceScopeFactory scopeFactory,
        IOptions<DeletionOptions> options,
        ILogger<AccountDeletionWorker> logger)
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
                var deletion = scope.ServiceProvider.GetRequiredService<IAccountDeletionService>();
                var processed = await deletion.ProcessPendingAsync(stoppingToken).ConfigureAwait(false);
                if (processed > 0)
                {
                    _logger.LogInformation("Completed {ProcessedCount} account deletions.", processed);
                }
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                _logger.LogError(exception, "Account deletion failed.");
            }

            var intervalSeconds = _options.Value.PollIntervalSeconds <= 0 ? 15 : _options.Value.PollIntervalSeconds;
            await Task.Delay(TimeSpan.FromSeconds(intervalSeconds), stoppingToken).ConfigureAwait(false);
        }
    }
}
