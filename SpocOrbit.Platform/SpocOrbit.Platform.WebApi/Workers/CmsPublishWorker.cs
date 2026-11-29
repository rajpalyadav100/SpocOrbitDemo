using Microsoft.Extensions.Options;
using SpocOrbit.Platform.Application.Ports.In;

namespace SpocOrbit.Platform.WebApi.Workers;

/// <summary>
/// BE-ON-015: background worker that publishes queued (approved) CMS changes. The logic lives in <see cref="ICmsChangeService.ProcessPendingAsync"/>;
/// this class owns the timer, the per-tick DI scope, cancellation and error isolation. Changes are claimed atomically in the database (UPDLOCK, READPAST
/// with a lease), so several instances never publish the same change. Gated by "Cms:Worker:Enabled"; the feature switch "Cms:Enabled" also stops processing.
/// </summary>
public sealed class CmsPublishWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly CmsPublishOptions _options;
    private readonly ILogger<CmsPublishWorker> _logger;

    public CmsPublishWorker(IServiceScopeFactory scopeFactory, IOptions<CmsPublishOptions> options, ILogger<CmsPublishWorker> logger)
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
        _logger.LogInformation("CMS publish worker started; polling every {Interval}", interval);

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

        _logger.LogInformation("CMS publish worker stopping");
    }

    private async Task RunOnceAsync(CancellationToken ct)
    {
        var lease = TimeSpan.FromSeconds(Math.Max(30, _options.LeaseSeconds));
        var batch = Math.Clamp(_options.BatchSize, 1, 20);

        try
        {
            using var scope = _scopeFactory.CreateScope();
            var service = scope.ServiceProvider.GetRequiredService<ICmsChangeService>();
            var processed = await service.ProcessPendingAsync(lease, batch, ct);
            if (processed > 0)
            {
                _logger.LogInformation("CMS publish worker processed {Count} change(s)", processed);
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "CMS publish worker iteration failed; continuing");
        }
    }
}
