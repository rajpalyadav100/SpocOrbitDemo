using SpocOrbit.Platform.Application.Models.Billing;

namespace SpocOrbit.Platform.Application.Ports.In;

/// <summary>
/// BE-FIX-BILL-001: Owner-only plan upgrade through provider-hosted checkout. The plan changes only from a
/// verified provider event (or a server-side session lookup), never from the browser redirect.
/// Failures are <c>BillingException</c>s with stable codes.
/// </summary>
public interface IBillingService
{
    Task<UpgradePreviewResponse> PreviewUpgradeAsync(BillingActor actor, string planCode, string? interval, CancellationToken ct = default);

    Task<CheckoutSessionResponse> CreateCheckoutSessionAsync(BillingActor actor, CheckoutSessionInput input, CancellationToken ct = default);

    /// <summary>Session status; if still Open, asks the provider and applies the same idempotent update as the webhook.</summary>
    Task<CheckoutSessionResponse> GetCheckoutSessionAsync(BillingActor actor, Guid sessionId, CancellationToken ct = default);

    /// <summary>BE-BILL-002: checks the Checkout success signature. Moves the session to PaymentVerified only; the plan changes when the provider confirms the subscription.</summary>
    Task<VerifyPaymentResponse> VerifyCheckoutPaymentAsync(BillingActor actor, Guid sessionId, VerifyPaymentInput input, CancellationToken ct = default);

    /// <summary>DG-FIX-BILL-003: the customer abandoned checkout. Closes the session if it is still Open so another plan can be chosen; a paid or finished session is left alone. Idempotent.</summary>
    Task CancelCheckoutSessionAsync(BillingActor actor, Guid sessionId, CancellationToken ct = default);

    /// <summary>Verifies and applies a provider event. A processed duplicate is acknowledged without changes.
    /// <paramref name="eventId"/> is the provider's event-id header (Razorpay); Stripe carries it in the body.</summary>
    Task<WebhookResult> ProcessWebhookAsync(string provider, string payload, string? signatureHeader, string? eventId = null, CancellationToken ct = default);

    /// <summary>BE-BILL-002: asks the provider about sessions still waiting for confirmation and applies the same idempotent update as the webhook. Returns how many were checked.</summary>
    Task<int> ReconcilePendingAsync(TimeSpan minAge, int batchSize, CancellationToken ct = default);

    /// <summary>BILL-XXX: schedules cancellation at the end of the paid period (Owner only). Local state only: Razorpay
    /// Orders have no provider subscription to cancel. The paid plan stays effective until the returned <c>AccessUntil</c>.</summary>
    Task<SubscriptionCancellationResponse> CancelSubscriptionAsync(BillingActor actor, CancellationToken ct = default);

    /// <summary>BILL-XXX: withdraws a scheduled cancellation before the period ends (Owner only).</summary>
    Task<SubscriptionCancellationResponse> ResumeSubscriptionAsync(BillingActor actor, CancellationToken ct = default);

    /// <summary>BILL-XXX: moves subscriptions whose paid plan has ended to the Free plan (cancelled ones always; lapsed ones
    /// only when enabled). Idempotent; usage counters are not touched. Returns how many subscriptions were moved.</summary>
    Task<int> ExpireDueSubscriptionsAsync(int batchSize, CancellationToken ct = default);
}
