using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Ports.In;

namespace SpocOrbit.Platform.WebApi.Workers;

/// <summary>
/// BE-ON-008: drains sitemap validation runs queued by the validate endpoint. Claims one run atomically (UPDLOCK, READPAST + lease), discovers and downloads the
/// website's sitemaps through the SSRF-guarded text fetcher (bounded concurrency, request pacing, bounded retries, size/URL/depth limits), compares them with the
/// audit's crawl and writes findings and the snapshot. Gated by "Analysis:Sitemap:Enabled"; creates a DI scope per iteration; a run's failure never stops the
/// loop and never touches the website crawl. Uses the existing hosted-service pattern: no new scheduler, queue or crawler infrastructure.
/// </summary>
public sealed class SitemapAuditWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly SitemapAuditOptions _options;
    private readonly ILogger<SitemapAuditWorker> _logger;

    public SitemapAuditWorker(IServiceScopeFactory scopeFactory, SitemapAuditOptions options, ILogger<SitemapAuditWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _options = options;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var idle = TimeSpan.FromSeconds(Math.Max(2, _options.PollIntervalSeconds));
        var lease = TimeSpan.FromSeconds(Math.Max(60, _options.LeaseSeconds));
        _logger.LogInformation("Sitemap validation worker started (idle poll {Idle})", idle);

        while (!stoppingToken.IsCancellationRequested)
        {
            var handled = 0;
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var service = scope.ServiceProvider.GetRequiredService<ISitemapAuditService>();
                handled = await service.ProcessPendingAsync(lease, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Sitemap validation iteration failed; continuing");
            }

            if (handled == 0)
            {
                try { await Task.Delay(idle, stoppingToken); }
                catch (OperationCanceledException) { break; }
            }
        }

        _logger.LogInformation("Sitemap validation worker stopping");
    }
}
