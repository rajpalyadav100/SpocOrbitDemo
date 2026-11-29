using SpocOrbit.Platform.Application.Ports.In;
using Microsoft.Extensions.Options;

namespace SpocOrbit.Platform.WebApi.Workers;

/// <summary>
/// Background worker (BE-BILL-002) that periodically asks the payment provider about checkout sessions still waiting for
/// confirmation and applies the same idempotent update as the webhook, so a lost webhook never leaves a paid workspace on
/// the old plan. The logic lives in <see cref="IBillingService.ReconcilePendingAsync"/>; this class owns the timer, the
/// per-tick DI scope, cancellation and error isolation. Running on several instances is safe: applying a session is idempotent.
/// Gated by "Billing:Reconciliation:Enabled"; it does nothing while the provider is not configured.
/// BILL-XXX: each tick also runs the subscription expiry pass (<see cref="IBillingService.ExpireDueSubscriptionsAsync"/>),
/// independent of the provider, so a cancelled plan ends on time even without a provider event. Its rules are in
/// "Billing:Subscription"; the pass is isolated so a failure in one step never skips the other.
/// </summary>
public sealed class BillingReconciliationWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly BillingReconciliationOptions _options;
    private readonly ILogger<BillingReconciliationWorker> _logger;

    public BillingReconciliationWorker(IServiceScopeFactory scopeFactory, IOptions<BillingReconciliationOptions> options,
        ILogger<BillingReconciliationWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _options = options.Value;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var interval = TimeSpan.FromSeconds(Math.Max(30, _options.PollIntervalSeconds));
        _logger.LogInformation("Billing reconciliation worker started; polling every {Interval}", interval);

        using var timer = new PeriodicTimer(interval);
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                try
                {
                    using var scope = _scopeFactory.CreateScope();
                    var billing = scope.ServiceProvider.GetRequiredService<IBillingService>();
                    var checkedCount = await billing.ReconcilePendingAsync(
                        TimeSpan.FromSeconds(Math.Max(0, _options.MinAgeSeconds)), Math.Clamp(_options.BatchSize, 1, 200), stoppingToken);
                    if (checkedCount > 0)
                        _logger.LogInformation("Billing reconciliation checked {Count} session(s)", checkedCount);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Billing reconciliation iteration failed; continuing");
                }

                try
                {
                    using var scope = _scopeFactory.CreateScope();
                    var billing = scope.ServiceProvider.GetRequiredService<IBillingService>();
                    var expired = await billing.ExpireDueSubscriptionsAsync(Math.Clamp(_options.BatchSize, 1, 200), stoppingToken);
                    if (expired > 0)
                        _logger.LogInformation("Billing expiry moved {Count} subscription(s) to the fallback plan", expired);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Billing expiry iteration failed; continuing");
                }
            }
        }
        catch (OperationCanceledException)
        {
            // shutting down
        }

        _logger.LogInformation("Billing reconciliation worker stopping");
    }
}
