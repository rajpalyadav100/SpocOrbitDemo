using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Ports.In;

namespace SpocOrbit.Platform.WebApi.Workers;

/// <summary>
/// DG-ON-005: drains analysis runs queued by the run endpoint. Claims one run atomically (UPDLOCK, READPAST + lease), analyzes the audit's stored
/// page facts and writes the snapshot. Gated by "Analysis:Metadata:Enabled"; creates a DI scope per iteration; a run's failure never stops the loop.
/// </summary>
public sealed class MetadataAnalysisWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly MetadataAnalysisOptions _options;
    private readonly ILogger<MetadataAnalysisWorker> _logger;

    public MetadataAnalysisWorker(IServiceScopeFactory scopeFactory, MetadataAnalysisOptions options, ILogger<MetadataAnalysisWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _options = options;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var idle = TimeSpan.FromSeconds(Math.Max(2, _options.PollIntervalSeconds));
        var lease = TimeSpan.FromSeconds(Math.Max(60, _options.LeaseSeconds));
        _logger.LogInformation("Metadata analysis worker started (idle poll {Idle})", idle);

        while (!stoppingToken.IsCancellationRequested)
        {
            var handled = 0;
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var service = scope.ServiceProvider.GetRequiredService<IMetadataAnalysisService>();
                handled = await service.ProcessPendingAsync(lease, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Metadata analysis iteration failed; continuing");
            }

            if (handled == 0)
            {
                try { await Task.Delay(idle, stoppingToken); }
                catch (OperationCanceledException) { break; }
            }
        }

        _logger.LogInformation("Metadata analysis worker stopping");
    }
}
