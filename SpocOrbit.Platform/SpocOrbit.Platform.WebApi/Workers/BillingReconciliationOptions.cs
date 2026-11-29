namespace SpocOrbit.Platform.WebApi.Workers;

/// <summary>BE-BILL-002: configuration for the billing reconciliation worker (bound from "Billing:Reconciliation").</summary>
public sealed class BillingReconciliationOptions
{
    public const string SectionName = "Billing:Reconciliation";

    /// <summary>Master switch. Disable on instances that shouldn't run the job.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>How often the worker looks for sessions still waiting for the provider's confirmation (default 10 minutes).</summary>
    public int PollIntervalSeconds { get; set; } = 600;

    /// <summary>A session must be at least this old before the provider is asked (the webhook normally arrives first).</summary>
    public int MinAgeSeconds { get; set; } = 120;

    /// <summary>Sessions checked per run.</summary>
    public int BatchSize { get; set; } = 25;
}
