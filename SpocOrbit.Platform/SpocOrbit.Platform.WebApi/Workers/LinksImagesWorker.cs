using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Ports.In;

namespace SpocOrbit.Platform.WebApi.Workers;

/// <summary>
/// DG-ON-007: drains link and image analysis runs queued by the run endpoint. Claims one run atomically (UPDLOCK, READPAST + lease), extracts the audit's links
/// and images from stored page facts, validates link targets and image URLs through the safe fetcher (bounded concurrency, per-host pacing, bounded retries)
/// and writes the snapshot. Gated by "Analysis:LinksImages:Enabled"; creates a DI scope per iteration; a run's failure never stops the loop. Uses the existing
/// hosted-service pattern: no new scheduler, queue or crawler infrastructure.
/// </summary>
public sealed class LinksImagesWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly LinksImagesOptions _options;
    private readonly ILogger<LinksImagesWorker> _logger;

    public LinksImagesWorker(IServiceScopeFactory scopeFactory, LinksImagesOptions options, ILogger<LinksImagesWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _options = options;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var idle = TimeSpan.FromSeconds(Math.Max(2, _options.PollIntervalSeconds));
        var lease = TimeSpan.FromSeconds(Math.Max(60, _options.LeaseSeconds));
        _logger.LogInformation("Link and image analysis worker started (idle poll {Idle})", idle);

        while (!stoppingToken.IsCancellationRequested)
        {
            var handled = 0;
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var service = scope.ServiceProvider.GetRequiredService<ILinksImagesService>();
                handled = await service.ProcessPendingAsync(lease, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Link and image analysis iteration failed; continuing");
            }

            if (handled == 0)
            {
                try { await Task.Delay(idle, stoppingToken); }
                catch (OperationCanceledException) { break; }
            }
        }

        _logger.LogInformation("Link and image analysis worker stopping");
    }
}
