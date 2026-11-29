using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Ports.In;

namespace SpocOrbit.Platform.WebApi.Workers;

/// <summary>
/// DG-ON-012: drains page performance audits queued by the audit endpoints. Claims one audit atomically (UPDLOCK, READPAST + lease), measures its pending pages through the
/// performance provider target by target (retrying provider timeouts and rate limits), and stores metrics, issues and rule-based recommendations. Gated by
/// "Analysis:Performance:Enabled"; creates a DI scope per iteration; an audit's failure never stops the loop (the service retries unexpected failures and marks a page that fails).
/// Uses the existing hosted-service pattern: no new scheduler, queue or crawler infrastructure.
/// </summary>
public sealed class PerformanceAuditWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly PerformanceOptions _options;
    private readonly ILogger<PerformanceAuditWorker> _logger;

    public PerformanceAuditWorker(IServiceScopeFactory scopeFactory, PerformanceOptions options, ILogger<PerformanceAuditWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _options = options;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var idle = TimeSpan.FromSeconds(Math.Max(2, _options.PollIntervalSeconds));
        var lease = TimeSpan.FromSeconds(Math.Max(60, _options.LeaseSeconds));
        _logger.LogInformation("Performance audit worker started (idle poll {Idle})", idle);

        while (!stoppingToken.IsCancellationRequested)
        {
            var handled = 0;
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var service = scope.ServiceProvider.GetRequiredService<IPerformanceService>();
                handled = await service.ProcessPendingAsync(lease, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Performance audit iteration failed; continuing");
            }

            if (handled == 0)
            {
                try { await Task.Delay(idle, stoppingToken); }
                catch (OperationCanceledException) { break; }
            }
        }

        _logger.LogInformation("Performance audit worker stopping");
    }
}
