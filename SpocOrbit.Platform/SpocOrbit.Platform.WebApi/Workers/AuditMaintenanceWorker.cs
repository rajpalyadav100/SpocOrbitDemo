using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Application.Services;
using Microsoft.Extensions.Options;

namespace SpocOrbit.Platform.WebApi.Workers;

/// <summary>
/// Background worker (DG-ON-013 F2) that retries failed audit notification deliveries and runs the audit retention cleanup.
/// The logic lives in <see cref="IAuditNotificationService"/> and <see cref="IAuditRetentionService"/>; this class owns the timer,
/// the per-tick DI scope, cancellation and error isolation. Cleanup is claimed per policy and day in the database
/// (seo_audit_cleanup_runs), so several instances never run the same cleanup twice. Gated by "Audit:Maintenance:Enabled";
/// cleanup additionally by "Audit:Maintenance:CleanupEnabled" (off by default).
/// GAP-25: also deletes stale rows of the shared per-host pacing table (crawl_host_rate_slots), at most once per
/// "Audit:Maintenance:HostRateSlotCleanupIntervalMinutes"; the delete is idempotent, so several instances may run it.
/// </summary>
public sealed class AuditMaintenanceWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly AuditMaintenanceOptions _options;
    private readonly ILogger<AuditMaintenanceWorker> _logger;
    private DateTimeOffset _lastHostRateSlotCleanup = DateTimeOffset.MinValue;

    public AuditMaintenanceWorker(IServiceScopeFactory scopeFactory, IOptions<AuditMaintenanceOptions> options, ILogger<AuditMaintenanceWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _options = options.Value;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var interval = TimeSpan.FromSeconds(Math.Max(30, _options.PollIntervalSeconds));
        _logger.LogInformation("Audit maintenance worker started; polling every {Interval} (cleanup enabled: {Cleanup})", interval, _options.CleanupEnabled);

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

        _logger.LogInformation("Audit maintenance worker stopping");
    }

    private async Task RunOnceAsync(CancellationToken ct)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();

            var notifications = scope.ServiceProvider.GetRequiredService<IAuditNotificationService>();
            var retried = await notifications.RetryFailedDeliveriesAsync(
                AuditNotificationService.MaxDeliveryAttempts, TimeSpan.FromSeconds(Math.Max(0, _options.DeliveryRetryWaitSeconds)),
                Math.Clamp(_options.DeliveryBatchSize, 1, 200), ct);
            if (retried > 0)
            {
                _logger.LogInformation("Audit notification retry attempted {Count} delivery(ies)", retried);
            }

            if (_options.CleanupEnabled)
            {
                var retention = scope.ServiceProvider.GetRequiredService<IAuditRetentionService>();
                var runs = await retention.RunCleanupAsync(ct);
                if (runs > 0)
                {
                    _logger.LogInformation("Audit retention cleanup executed {Count} run(s)", runs);
                }

                // DG-ON-014 F2.9: expired On-Page export files (bytes only; records and audit snapshots are kept), one claimed run per organization and day.
                var exports = scope.ServiceProvider.GetRequiredService<IOnPageReportExportService>();
                var exportRuns = await exports.RunCleanupAsync(ct);
                if (exportRuns > 0)
                {
                    _logger.LogInformation("On-Page export file cleanup executed {Count} run(s)", exportRuns);
                }
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Audit maintenance iteration failed; continuing");
        }

        await PurgeHostRateSlotsAsync(ct);
    }

    /// <summary>GAP-25: throttled, isolated cleanup of the shared host pacing table; a failure never affects the other maintenance steps.</summary>
    private async Task PurgeHostRateSlotsAsync(CancellationToken ct)
    {
        if (!_options.HostRateSlotCleanupEnabled) return;

        var now = DateTimeOffset.UtcNow;
        var every = TimeSpan.FromMinutes(Math.Max(5, _options.HostRateSlotCleanupIntervalMinutes));
        if (now - _lastHostRateSlotCleanup < every) return;
        _lastHostRateSlotCleanup = now;

        try
        {
            using var scope = _scopeFactory.CreateScope();
            var maintenance = scope.ServiceProvider.GetRequiredService<IHostRateSlotMaintenanceService>();
            var deleted = await maintenance.PurgeStaleSlotsAsync(
                TimeSpan.FromHours(Math.Max(1, _options.HostRateSlotRetentionHours)), _options.HostRateSlotCleanupBatchSize, ct);
            if (deleted > 0)
            {
                _logger.LogInformation("Host rate slot cleanup deleted {Count} stale row(s)", deleted);
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Host rate slot cleanup failed; continuing");
        }
    }
}
