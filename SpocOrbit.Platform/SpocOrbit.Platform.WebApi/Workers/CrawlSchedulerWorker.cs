using SpocOrbit.Platform.Application.Ports.In;
using Microsoft.Extensions.Options;

namespace SpocOrbit.Platform.WebApi.Workers;

/// <summary>
/// Background worker (DG-CRAWL-002) that periodically creates weekly crawl jobs from due schedules.
/// The actual logic lives in <see cref="ICrawlSchedulerService"/>; this class only owns the timer,
/// per-tick DI scope, cancellation and top-level error isolation.
/// </summary>
public sealed class CrawlSchedulerWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly CrawlSchedulerOptions _options;
    private readonly ILogger<CrawlSchedulerWorker> _logger;

    public CrawlSchedulerWorker(
        IServiceScopeFactory scopeFactory,
        IOptions<CrawlSchedulerOptions> options,
        ILogger<CrawlSchedulerWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _options = options.Value;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var interval = TimeSpan.FromSeconds(Math.Max(5, _options.PollIntervalSeconds));
        _logger.LogInformation("Crawl scheduler worker started; polling every {Interval}", interval);

        using var timer = new PeriodicTimer(interval);
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var scheduler = scope.ServiceProvider.GetRequiredService<ICrawlSchedulerService>();
                var created = await scheduler.RunDueSchedulesAsync(stoppingToken);
                if (created > 0)
                {
                    _logger.LogInformation("Crawl scheduler created {Created} job(s)", created);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break; // graceful shutdown
            }
            catch (Exception ex)
            {
                // Transient failure — log and let the next tick retry.
                _logger.LogError(ex, "Crawl scheduler tick failed; will retry next interval");
            }

            try
            {
                await timer.WaitForNextTickAsync(stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }

        _logger.LogInformation("Crawl scheduler worker stopping");
    }
}
