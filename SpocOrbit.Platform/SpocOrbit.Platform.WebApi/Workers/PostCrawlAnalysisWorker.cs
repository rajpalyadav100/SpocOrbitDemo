using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Ports.In;

namespace SpocOrbit.Platform.WebApi.Workers;

/// <summary>
/// DG-ON-XXX: advances the automatic post-crawl analyses (start the website's selected On-Page analyses, then generate recommendations
/// once they finished). Claims one run atomically (UPDLOCK, READPAST + lease). Gated by "Analysis:PostCrawl:Enabled"; creates a DI scope
/// per iteration; a run's failure never stops the loop.
/// </summary>
public sealed class PostCrawlAnalysisWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly PostCrawlAnalysisOptions _options;
    private readonly ILogger<PostCrawlAnalysisWorker> _logger;

    public PostCrawlAnalysisWorker(IServiceScopeFactory scopeFactory, PostCrawlAnalysisOptions options, ILogger<PostCrawlAnalysisWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _options = options;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var idle = TimeSpan.FromSeconds(Math.Max(2, _options.PollIntervalSeconds));
        _logger.LogInformation("Post-crawl analysis worker started (idle poll {Idle})", idle);

        while (!stoppingToken.IsCancellationRequested)
        {
            var handled = 0;
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var service = scope.ServiceProvider.GetRequiredService<IPostCrawlAnalysisService>();
                handled = await service.ProcessNextAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Post-crawl analysis iteration failed; continuing");
            }

            if (handled == 0)
            {
                try { await Task.Delay(idle, stoppingToken); }
                catch (OperationCanceledException) { break; }
            }
        }

        _logger.LogInformation("Post-crawl analysis worker stopping");
    }
}
