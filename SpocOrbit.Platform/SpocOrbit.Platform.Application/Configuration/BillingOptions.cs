namespace SpocOrbit.Platform.Application.Configuration;

/// <summary>BE-FIX-BILL-001: payment provider and checkout settings (bound from the "Billing" config section).
/// <see cref="SecretKey"/> and <see cref="WebhookSecret"/> must come from user-secrets / environment
/// (<c>Billing__SecretKey</c>, <c>Billing__WebhookSecret</c>, Key Vault in the cloud), never appsettings.</summary>
public sealed class BillingOptions
{
    public const string SectionName = "Billing";

    /// <summary>Provider name used in the webhook route (<c>/billing/webhooks/{provider}</c>).</summary>
    public string Provider { get; set; } = "stripe";

    /// <summary>BE-BILL-002: the only provider that is registered and called ("Razorpay"; "Stripe" only when
    /// <c>Providers:Stripe:Enabled</c> is true). Stripe code is kept but disabled.</summary>
    public string ActiveProvider { get; set; } = "Razorpay";

    /// <summary>BE-BILL-002: non-secret per-provider settings.</summary>
    public BillingProvidersOptions Providers { get; set; } = new();

    /// <summary>BE-BILL-002: Razorpay credentials (<c>Billing:Razorpay:*</c>, Key Vault names <c>Billing--Razorpay--KeyId</c> etc.).
    /// KeyId is public (sent to Checkout); KeySecret and WebhookSecret never leave the server.</summary>
    public RazorpaySecretsOptions Razorpay { get; set; } = new();

    /// <summary>True when Razorpay is the provider in use (and not replaced by the Development-only fake).</summary>
    public bool IsRazorpayActive =>
        string.Equals(ActiveProvider, "Razorpay", StringComparison.OrdinalIgnoreCase)
        && Providers.Razorpay.Enabled
        && !string.Equals(Provider, "fake", StringComparison.OrdinalIgnoreCase);

    public string ApiUrl { get; set; } = "https://api.stripe.com/v1/";

    public string SecretKey { get; set; } = string.Empty;

    public string WebhookSecret { get; set; } = string.Empty;

    public int TimeoutSeconds { get; set; } = 15;

    /// <summary>Checkout return URLs are built from this base on the server; the client never supplies them.</summary>
    public string ReturnBaseUrl { get; set; } = string.Empty;

    /// <summary>Rollback flag (<c>Billing:SelfServeUpgrade:Enabled</c>): off blocks new checkout sessions only; the webhook stays active.</summary>
    public SelfServeUpgradeOptions SelfServeUpgrade { get; set; } = new();

    /// <summary>Provider price IDs by plan code (STARTER / PRO / AGENCY), per environment.</summary>
    public Dictionary<string, BillingPlanOptions> Plans { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>BILL-XXX: when paid plans end (<c>Billing:Subscription</c>).</summary>
    public SubscriptionLifecycleOptions Subscription { get; set; } = new();
}

/// <summary>
/// BILL-XXX: subscription expiry rules. A cancelled subscription always ends at its period end. Expiring a paid plan
/// whose period passed WITHOUT a cancellation (Razorpay Orders never renew on their own) is a rollout decision: it stays
/// off, and then log-only, until <see cref="ExpireLapsedEnabled"/> is true and <see cref="ExpireLapsedDryRun"/> is false.
/// </summary>
public sealed class SubscriptionLifecycleOptions
{
    /// <summary>Expire paid subscriptions whose period ended without a cancellation.</summary>
    public bool ExpireLapsedEnabled { get; set; }

    /// <summary>While true, lapsed subscriptions are only counted and logged; access is not changed.</summary>
    public bool ExpireLapsedDryRun { get; set; } = true;

    /// <summary>Extra time after the period end before a lapsed (not cancelled) paid plan ends. Clamped to 0..720 hours.</summary>
    public int LapsedGraceHours { get; set; } = 24;

    public bool EnforcesLapsedExpiry => ExpireLapsedEnabled && !ExpireLapsedDryRun;

    public TimeSpan LapsedGrace => TimeSpan.FromHours(Math.Clamp(LapsedGraceHours, 0, 720));
}

public sealed class SelfServeUpgradeOptions
{
    public bool Enabled { get; set; } = true;
}

public sealed class BillingPlanOptions
{
    /// <summary>BUG-BILL-001: provider price ID for monthly billing (not a secret; per environment).</summary>
    public string ProviderPriceIdMonthly { get; set; } = string.Empty;

    /// <summary>Stored for later; yearly billing is not offered yet (the validators accept only Month).</summary>
    public string ProviderPriceIdYearly { get; set; } = string.Empty;
}

/// <summary>BE-BILL-002: <c>Billing:Providers</c>.</summary>
public sealed class BillingProvidersOptions
{
    public StripeProviderOptions Stripe { get; set; } = new();
    public RazorpayProviderOptions Razorpay { get; set; } = new();
}

/// <summary>Stripe provider disabled — see BE-BILL-002. Re-enabling needs its own ticket.</summary>
public sealed class StripeProviderOptions
{
    public bool Enabled { get; set; }
}

public sealed class RazorpayProviderOptions
{
    public bool Enabled { get; set; } = true;
    public string ApiBaseUrl { get; set; } = "https://api.razorpay.com/v1/";
    public string CheckoutName { get; set; } = "SpocOrbit";
}

public sealed class RazorpaySecretsOptions
{
    public string KeyId { get; set; } = string.Empty;
    public string KeySecret { get; set; } = string.Empty;
    public string WebhookSecret { get; set; } = string.Empty;
}
