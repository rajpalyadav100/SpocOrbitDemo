using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Application.Verification;

namespace SpocOrbit.Platform.WebApi.Workers;

/// <summary>
/// Background worker (BE-FIX-002) that claims queued fix-verification runs and executes them. A run is claimed atomically with a
/// lease (UPDLOCK, READPAST) so several instances never run the same one; a crashed instance's run is picked up again when the
/// lease lapses, up to the attempt limit, and runs past their expiry are closed as Expired / TIMEOUT. A failing run never stops the
/// loop. Gated by "Verification:Enabled" (the API still accepts and queues requests when it is off).
/// </summary>
public sealed class VerificationRunnerWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly VerificationOptions _options;
    private readonly ILogger<VerificationRunnerWorker> _logger;

    public VerificationRunnerWorker(IServiceScopeFactory scopeFactory, VerificationOptions options, ILogger<VerificationRunnerWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _options = options;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var idle = TimeSpan.FromSeconds(Math.Max(1, _options.PollIntervalSeconds));
        _logger.LogInformation("Verification runner worker started (idle poll {Idle})", idle);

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
                _logger.LogError(ex, "Verification runner iteration failed; continuing");
            }

            if (!handled)
            {
                try { await Task.Delay(idle, stoppingToken); }
                catch (OperationCanceledException) { break; }
            }
        }

        _logger.LogInformation("Verification runner worker stopping");
    }

    private async Task<bool> RunOnceAsync(CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var runs = scope.ServiceProvider.GetRequiredService<IVerificationRunRepository>();
        var now = DateTimeOffset.UtcNow;

        var expired = await runs.ExpireOverdueAsync(now, ct);
        if (expired > 0)
            _logger.LogWarning("Expired {Count} verification run(s) that did not finish in time", expired);

        var run = await runs.ClaimNextAsync(now, TimeSpan.FromSeconds(Math.Max(10, _options.LeaseSeconds)), ct);
        if (run is null)
            return false;

        _logger.LogInformation("Verification runner claimed run {RunId} ({Strategy}, attempt {Attempt})", run.Id, run.Strategy, run.Attempt);
        var executor = scope.ServiceProvider.GetRequiredService<IVerificationExecutionService>();
        await executor.ExecuteAsync(run, ct);
        return true;
    }
}
