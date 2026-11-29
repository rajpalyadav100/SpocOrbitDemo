using Microsoft.Extensions.Options;
using SpocOrbit.Platform.Application.Ports.In;

namespace SpocOrbit.Platform.WebApi.Workers;

/// <summary>
/// DG-ON-014: background worker that generates queued On-Page reports. The logic lives in <see cref="IOnPageReportService.ProcessPendingAsync"/>;
/// this class owns the timer, the per-tick DI scope, cancellation and error isolation. Reports are claimed atomically in the database
/// (UPDLOCK, READPAST with a lease), so several instances never generate the same report. Gated by "OnPageReports:Worker:Enabled".
/// </summary>
public sealed class OnPageReportWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly OnPageReportOptions _options;
    private readonly ILogger<OnPageReportWorker> _logger;

    public OnPageReportWorker(IServiceScopeFactory scopeFactory, IOptions<OnPageReportOptions> options, ILogger<OnPageReportWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _options = options.Value;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.Enabled)
        {
            return;
        }

        var interval = TimeSpan.FromSeconds(Math.Max(5, _options.PollIntervalSeconds));
        _logger.LogInformation("On-Page report worker started; polling every {Interval}", interval);

        using var timer = new PeriodicTimer(interval);
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                await RunOnceAsync(stoppingToken);
            }
        }
        catch (OperationCanceledException)
        {
            // shutting down
        }

        _logger.LogInformation("On-Page report worker stopping");
    }

    private async Task RunOnceAsync(CancellationToken ct)
    {
        var lease = TimeSpan.FromSeconds(Math.Max(30, _options.LeaseSeconds));
        var batch = Math.Clamp(_options.BatchSize, 1, 20);

        try
        {
            using var scope = _scopeFactory.CreateScope();
            var service = scope.ServiceProvider.GetRequiredService<IOnPageReportService>();
            var processed = await service.ProcessPendingAsync(lease, batch, ct);
            if (processed > 0)
            {
                _logger.LogInformation("On-Page report worker processed {Count} report(s)", processed);
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "On-Page report worker iteration failed; continuing");
        }

        // DG-ON-014 Flow 2: the same worker generates queued exports (own scope, so a report failure never blocks exports and vice versa).
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var exports = scope.ServiceProvider.GetRequiredService<IOnPageReportExportService>();
            var processed = await exports.ProcessPendingAsync(lease, batch, ct);
            if (processed > 0)
            {
                _logger.LogInformation("On-Page report worker processed {Count} export(s)", processed);
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "On-Page export processing failed; continuing");
        }
    }
}
