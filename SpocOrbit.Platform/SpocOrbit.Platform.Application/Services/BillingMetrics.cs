using System.Diagnostics.Metrics;

namespace SpocOrbit.Platform.Application.Services;

/// <summary>BE-BILL-002 billing signals (same approach as <c>FixMetrics</c>). Tags are plan codes, event names, outcomes and
/// provider error codes only — never ids, emails, amounts or payload content.</summary>
public static class BillingMetrics
{
    public const string MeterName = "SpocOrbit.Billing";

    private static readonly Meter Meter = new(MeterName);
    private static readonly Counter<long> SubscriptionCreated = Meter.CreateCounter<long>("billing.razorpay.subscription_created");
    private static readonly Counter<long> PaymentVerified = Meter.CreateCounter<long>("billing.razorpay.payment_verified");
    private static readonly Counter<long> SignatureInvalid = Meter.CreateCounter<long>("billing.razorpay.signature_invalid");
    private static readonly Counter<long> Webhook = Meter.CreateCounter<long>("billing.razorpay.webhook");
    private static readonly Counter<long> ApiErrors = Meter.CreateCounter<long>("billing.razorpay.api_errors");
    private static readonly Counter<long> UpgradeCompleted = Meter.CreateCounter<long>("billing.upgrade.completed");

    public static void RecordSubscriptionCreated(string plan) =>
        SubscriptionCreated.Add(1, new KeyValuePair<string, object?>("plan", plan));

    public static void RecordPaymentVerified() => PaymentVerified.Add(1);

    /// <param name="source">"checkout" or "webhook".</param>
    public static void RecordSignatureInvalid(string source) =>
        SignatureInvalid.Add(1, new KeyValuePair<string, object?>("source", source));

    public static void RecordWebhook(string eventType, string outcome) =>
        Webhook.Add(1, new KeyValuePair<string, object?>("event", eventType), new KeyValuePair<string, object?>("outcome", outcome));

    public static void RecordApiError(string operation, string code) =>
        ApiErrors.Add(1, new KeyValuePair<string, object?>("operation", operation), new KeyValuePair<string, object?>("code", code));

    public static void RecordUpgradeCompleted(string plan) =>
        UpgradeCompleted.Add(1, new KeyValuePair<string, object?>("plan", plan));
}
