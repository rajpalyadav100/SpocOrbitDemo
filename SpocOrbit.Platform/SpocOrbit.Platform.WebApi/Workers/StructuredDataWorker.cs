using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Ports.In;

namespace SpocOrbit.Platform.WebApi.Workers;

/// <summary>
/// BE-ON-009: drains structured data analysis runs queued by the run endpoint. Claims one run atomically (UPDLOCK, READPAST + lease), parses and validates the
/// JSON-LD/Microdata stored in the page facts page by page and writes entities, findings and the snapshot. Gated by "Analysis:StructuredData:Enabled"; creates a
/// DI scope per iteration; a run's failure never stops the loop (the service retries transient failures). Uses the existing hosted-service pattern: no new
/// scheduler, queue or crawler infrastructure.
/// </summary>
public sealed class StructuredDataWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly StructuredDataOptions _options;
    private readonly ILogger<StructuredDataWorker> _logger;

    public StructuredDataWorker(IServiceScopeFactory scopeFactory, StructuredDataOptions options, ILogger<StructuredDataWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _options = options;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var idle = TimeSpan.FromSeconds(Math.Max(2, _options.PollIntervalSeconds));
        var lease = TimeSpan.FromSeconds(Math.Max(60, _options.LeaseSeconds));
        _logger.LogInformation("Structured data analysis worker started (idle poll {Idle})", idle);

        while (!stoppingToken.IsCancellationRequested)
        {
            var handled = 0;
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var service = scope.ServiceProvider.GetRequiredService<IStructuredDataService>();
                handled = await service.ProcessPendingAsync(lease, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Structured data analysis iteration failed; continuing");
            }

            if (handled == 0)
            {
                try { await Task.Delay(idle, stoppingToken); }
                catch (OperationCanceledException) { break; }
            }
        }

        _logger.LogInformation("Structured data analysis worker stopping");
    }
}
