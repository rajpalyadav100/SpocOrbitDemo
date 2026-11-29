using SpocOrbit.Platform.Application.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace SpocOrbit.Platform.Infrastructure.Common.Configuration;

/// <summary>BUG-BILL-001: when a provider secret key is configured, logs a Critical message for every purchasable plan
/// (Starter, Pro, Agency) that has no monthly provider price ID, so the misconfiguration is visible at startup rather
/// than on the first customer click. Log-only on purpose: it never blocks startup (CI and the in-memory test host run
/// without billing configuration). Price IDs are not secrets, so they are named in the message.</summary>
public sealed class BillingPriceStartupCheck : IHostedService
{
    private static readonly string[] PurchasablePlans = { "STARTER", "PRO", "AGENCY" };

    private readonly BillingOptions _options;
    private readonly ILogger<BillingPriceStartupCheck> _logger;

    public BillingPriceStartupCheck(BillingOptions options, ILogger<BillingPriceStartupCheck> logger)
    {
        _options = options;
        _logger = logger;
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        if (_options.IsRazorpayActive)
        {
            CheckRazorpay();
            return Task.CompletedTask;
        }

        if (string.IsNullOrWhiteSpace(_options.SecretKey))
            return Task.CompletedTask;

        foreach (var plan in PurchasablePlans)
        {
            if (!_options.Plans.TryGetValue(plan, out var configured) || string.IsNullOrWhiteSpace(configured.ProviderPriceIdMonthly))
                _logger.LogCritical("Billing.Startup.PriceMissing plan={Plan}: set Billing:Plans:{Plan}:ProviderPriceIdMonthly, otherwise upgrades to this plan fail with BILLING.PLAN_NOT_PURCHASABLE", plan, plan);
        }
        return Task.CompletedTask;
    }

    /// <summary>BE-BILL-002: only Razorpay settings are checked while Razorpay is active (no Stripe keys are required). Names only; values are never logged.</summary>
    private void CheckRazorpay()
    {
        var missing = new List<string>();
        if (string.IsNullOrWhiteSpace(_options.Razorpay.KeyId)) missing.Add("Billing:Razorpay:KeyId");
        if (string.IsNullOrWhiteSpace(_options.Razorpay.KeySecret)) missing.Add("Billing:Razorpay:KeySecret");
        if (string.IsNullOrWhiteSpace(_options.Razorpay.WebhookSecret)) missing.Add("Billing:Razorpay:WebhookSecret");
        if (missing.Count > 0)
            _logger.LogCritical("Billing.Startup.RazorpayNotConfigured missing={Missing}: online upgrades return BILLING.PROVIDER_NOT_CONFIGURED or webhooks are rejected", string.Join(",", missing));
        // Razorpay charges the plans-table price, so no per-plan provider ids are checked.
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
