using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Ports.In;

namespace SpocOrbit.Platform.WebApi.Workers;

/// <summary>
/// DG-ON-006: drains content analysis runs queued by the run endpoint. Claims one run atomically (UPDLOCK, READPAST + lease), analyzes the audit's stored
/// page facts and writes the snapshot. Gated by "Analysis:Content:Enabled"; creates a DI scope per iteration; a run's failure never stops the loop.
/// </summary>
public sealed class ContentAnalysisWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ContentAnalysisOptions _options;
    private readonly ILogger<ContentAnalysisWorker> _logger;

    public ContentAnalysisWorker(IServiceScopeFactory scopeFactory, ContentAnalysisOptions options, ILogger<ContentAnalysisWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _options = options;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var idle = TimeSpan.FromSeconds(Math.Max(2, _options.PollIntervalSeconds));
        var lease = TimeSpan.FromSeconds(Math.Max(60, _options.LeaseSeconds));
        _logger.LogInformation("Content analysis worker started (idle poll {Idle})", idle);

        while (!stoppingToken.IsCancellationRequested)
        {
            var handled = 0;
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var service = scope.ServiceProvider.GetRequiredService<IContentAnalysisService>();
                handled = await service.ProcessPendingAsync(lease, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Content analysis iteration failed; continuing");
            }

            if (handled == 0)
            {
                try { await Task.Delay(idle, stoppingToken); }
                catch (OperationCanceledException) { break; }
            }
        }

        _logger.LogInformation("Content analysis worker stopping");
    }
}
