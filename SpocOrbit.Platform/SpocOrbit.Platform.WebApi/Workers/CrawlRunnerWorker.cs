using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Application.Ports.Out;
using Microsoft.Extensions.Options;

namespace SpocOrbit.Platform.WebApi.Workers;

/// <summary>
/// Background worker (DG-CRAWL-003) that claims crawl jobs and runs the safe crawler.
/// One job is claimed atomically at a time (UPDLOCK, READPAST), so multiple workers scale
/// horizontally without duplicating work. Honours cancellation; a failing job never stops the loop.
/// GAP-15: the claim hands out a lease; a Running job is reclaimed only once its lease expired, so a job never has two runners.
/// </summary>
public sealed class CrawlRunnerWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly CrawlRunnerOptions _options;
    private readonly ILogger<CrawlRunnerWorker> _logger;

    public CrawlRunnerWorker(
        IServiceScopeFactory scopeFactory,
        IOptions<CrawlRunnerOptions> options,
        ILogger<CrawlRunnerWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _options = options.Value;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var idle = TimeSpan.FromSeconds(Math.Max(2, _options.PollIntervalSeconds));
        _logger.LogInformation("Crawl runner worker started (idle poll {Idle})", idle);

        while (!stoppingToken.IsCancellationRequested)
        {
            var handled = false;
            try
            {
                handled = await RunOnceAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Crawl runner iteration failed; continuing");
            }

            if (!handled)
            {
                // Nothing to do — wait before polling again. When a job was handled, loop straight
                // back to drain the queue.
                try { await Task.Delay(idle, stoppingToken); }
                catch (OperationCanceledException) { break; }
            }
        }

        _logger.LogInformation("Crawl runner worker stopping");
    }

    private async Task<bool> RunOnceAsync(CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var jobs = scope.ServiceProvider.GetRequiredService<ICrawlJobRepository>();

        // GAP-15 (replaces the DG-ON-002 stale re-queue): one atomic claim takes a Pending job, or a Running job whose lease
        // expired (its worker crashed or was stopped), so it neither blocks the website forever nor is lost. A job whose runner
        // is still renewing its lease is never touched.
        var crawlerOptions = scope.ServiceProvider.GetRequiredService<CrawlerOptions>();
        var startedAt = DateTimeOffset.UtcNow;
        var job = await jobs.ClaimNextPendingAsync(startedAt, Math.Max(60, crawlerOptions.LeaseSeconds),
            Math.Max(1, crawlerOptions.StaleJobMinutes), ct);
        if (job is null)
        {
            return false;
        }

        if (job.StartedAt is { } started && started < startedAt)
        {
            _logger.LogWarning("Crawl runner reclaimed job {JobId} (website {WebsiteId}) after its lease expired", job.Id, job.WebsiteId);
        }
        _logger.LogInformation("Crawl runner claimed job {JobId} (website {WebsiteId})", job.Id, job.WebsiteId);
        var executor = scope.ServiceProvider.GetRequiredService<ICrawlExecutionService>();
        await executor.ExecuteAsync(job, ct);
        return true;
    }
}
