using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Ports.In;

namespace SpocOrbit.Platform.WebApi.Workers;

/// <summary>
/// BE-ON-010: drains cannibalization analysis runs queued by the analyze endpoint. Claims one run atomically (UPDLOCK, READPAST + lease), analyzes the
/// audit's stored page facts with the website's active keyword mappings and persists candidates. Gated by "Analysis:Cannibalization:Enabled"; creates a DI
/// scope per iteration; a run's failure never stops the loop (transient failures are re-queued by the service, permanent ones marked Failed).
/// </summary>
public sealed class CannibalizationWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly CannibalizationOptions _options;
    private readonly ILogger<CannibalizationWorker> _logger;

    public CannibalizationWorker(IServiceScopeFactory scopeFactory, CannibalizationOptions options, ILogger<CannibalizationWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _options = options;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var idle = TimeSpan.FromSeconds(Math.Max(2, _options.PollIntervalSeconds));
        var lease = TimeSpan.FromSeconds(Math.Max(60, _options.LeaseSeconds));
        _logger.LogInformation("Cannibalization worker started (idle poll {Idle})", idle);

        while (!stoppingToken.IsCancellationRequested)
        {
            var handled = 0;
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var service = scope.ServiceProvider.GetRequiredService<ICannibalizationService>();
                handled = await service.ProcessPendingAsync(lease, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Cannibalization iteration failed; continuing");
            }

            if (handled == 0)
            {
                try { await Task.Delay(idle, stoppingToken); }
                catch (OperationCanceledException) { break; }
            }
        }

        _logger.LogInformation("Cannibalization worker stopping");
    }
}
