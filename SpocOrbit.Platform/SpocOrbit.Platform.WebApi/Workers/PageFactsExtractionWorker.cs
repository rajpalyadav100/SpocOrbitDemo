using Microsoft.Extensions.Options;
using SpocOrbit.Platform.Application.Ports.In;

namespace SpocOrbit.Platform.WebApi.Workers;

/// <summary>
/// DG-ON-003: drains Pending page-facts rows queued by the start-extraction API. Claims a bounded batch atomically
/// (UPDLOCK, READPAST + lease), re-fetches each page through the SSRF-guarded fetcher, extracts and persists. Creates a DI scope per
/// iteration; one page's failure never stops the batch or the loop.
/// </summary>
public sealed class PageFactsExtractionWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly PageFactsExtractionOptions _options;
    private readonly ILogger<PageFactsExtractionWorker> _logger;

    public PageFactsExtractionWorker(IServiceScopeFactory scopeFactory, IOptions<PageFactsExtractionOptions> options,
        ILogger<PageFactsExtractionWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _options = options.Value;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var idle = TimeSpan.FromSeconds(Math.Max(2, _options.PollIntervalSeconds));
        _logger.LogInformation("Page-facts extraction worker started (idle poll {Idle})", idle);

        while (!stoppingToken.IsCancellationRequested)
        {
            var handled = 0;
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var service = scope.ServiceProvider.GetRequiredService<IPageFactsExtractionService>();
                handled = await service.ProcessPendingAsync(_options.BatchSize, TimeSpan.FromSeconds(Math.Max(30, _options.LeaseSeconds)),
                    stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Page-facts extraction iteration failed; continuing");
            }

            if (handled == 0)
            {
                try { await Task.Delay(idle, stoppingToken); }
                catch (OperationCanceledException) { break; }
            }
        }

        _logger.LogInformation("Page-facts extraction worker stopping");
    }
}
