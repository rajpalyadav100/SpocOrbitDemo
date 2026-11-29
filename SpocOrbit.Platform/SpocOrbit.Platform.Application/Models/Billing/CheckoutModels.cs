namespace SpocOrbit.Platform.Application.Models.Billing;

// ---- BE-FIX-BILL-001 API outputs ----
public sealed record UpgradeChange(string Limit, long? From, long? To);

public sealed record UpgradePreviewResponse(
    string CurrentPlan,
    string TargetPlan,
    decimal Amount,
    string Currency,
    string Interval,
    decimal? ProrationAmount,
    bool RequiresCheckout,
    IReadOnlyList<UpgradeChange> Changes,
    string? Provider = null,
    string? ChangeType = null);

public sealed record SubscriptionSummary(string Plan, string Status, DateTimeOffset? CurrentPeriodEnd);

public sealed record CheckoutSessionResponse(
    Guid SessionId,
    string ProviderSessionId,
    string? CheckoutUrl,
    DateTimeOffset ExpiresAt,
    string Status,
    SubscriptionSummary? Subscription,
    string? Provider = null,
    CheckoutPayload? Checkout = null);

/// <summary>BE-BILL-002: what the browser needs to open the provider's Checkout modal. Only the public key id; never a secret.
/// <see cref="Amount"/> is in minor units (paise/cents) and always comes from the server's plan price.</summary>
public sealed record CheckoutPayload(
    string KeyId,
    string OrderId,
    long Amount,
    string Currency,
    string Name,
    string Description,
    CheckoutPrefill Prefill,
    IReadOnlyDictionary<string, string> Notes);

public sealed record CheckoutPrefill(string? Name, string? Email);

public sealed record VerifyPaymentInput(string PaymentId, string OrderId, string Signature);

public sealed record VerifyPaymentResponse(Guid SessionId, string Status, string SubscriptionStatus);

public sealed record WebhookResult(string Outcome);

// ---- service inputs ----
/// <summary>The caller as the billing service needs it: tenant and user from the JWT, and whether they hold the Owner role.</summary>
public sealed record BillingActor(Guid OrganizationId, Guid UserId, bool IsOwner, string? Email = null)
{
    /// <summary>Built from the JWT-derived <see cref="SpocOrbit.Platform.Domain.Abstractions.ICurrentUser"/>; never from the request.</summary>
    public static BillingActor From(SpocOrbit.Platform.Domain.Abstractions.ICurrentUser user) =>
        new(user.OrganizationId, user.UserId,
            user.Roles.Contains(SpocOrbit.Platform.Domain.Enum.OrganizationRole.Owner.ToString(), StringComparer.OrdinalIgnoreCase),
            user.Email);
}

public sealed record CheckoutSessionInput(string PlanCode, string? Interval, string? IdempotencyKey);

// ---- provider port models ----
public enum BillingEventKind
{
    Other = 0,
    CheckoutCompleted,
    CheckoutExpired,
    PaymentFailed,
    InvoicePaid,
    SubscriptionCancelled,

    /// <summary>BE-BILL-002: the subscription is active / was charged (Razorpay activated, charged).</summary>
    SubscriptionActive,

    /// <summary>BE-BILL-002: a payment attempt for a not-yet-active subscription failed (Razorpay payment.failed).</summary>
    SessionPaymentFailed
}

/// <summary>A signature-verified provider event, normalized so the service never sees provider payload shapes.</summary>
public sealed record BillingProviderEvent(
    string EventId,
    string Type,
    BillingEventKind Kind,
    string? ProviderSessionId,
    string? CustomerId,
    string? SubscriptionId,
    bool Paid,
    DateTimeOffset? PeriodEnd,
    Guid? NotesOrganizationId = null);

public enum ProviderSessionState
{
    Open = 0,
    Complete,
    Expired
}

public sealed record ProviderCheckoutRequest(
    Guid SessionId,
    Guid OrganizationId,
    string PlanCode,
    string PriceId,
    string? CustomerId,
    string SuccessUrl,
    string CancelUrl,
    DateTimeOffset ExpiresAt,
    string IdempotencyKey,
    string? CustomerEmail = null,
    decimal Amount = 0m,
    string Currency = "");

public sealed record ProviderCheckoutSession(
    string ProviderSessionId,
    string? Url,
    ProviderSessionState State,
    DateTimeOffset ExpiresAt,
    bool Paid,
    string? CustomerId,
    string? SubscriptionId,
    DateTimeOffset? PeriodEnd = null);

public sealed record ProviderPrice(decimal Amount, string Currency, string Interval);

// ---- Dapper rows ----
public sealed class CheckoutSessionRow
{
    public Guid Id { get; set; }
    public Guid OrganizationId { get; set; }
    public string PlanCode { get; set; } = string.Empty;
    public string BillingInterval { get; set; } = string.Empty;
    public string Provider { get; set; } = string.Empty;
    public string ProviderSessionId { get; set; } = string.Empty;
    public string? CheckoutUrl { get; set; }
    public string Status { get; set; } = string.Empty;
    public string IdempotencyKey { get; set; } = string.Empty;
    public Guid CreatedBy { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }

    // BE-BILL-002
    public string? ProviderCustomerId { get; set; }
    public string? ProviderPaymentId { get; set; }
    public DateTimeOffset? VerifiedAt { get; set; }
}
