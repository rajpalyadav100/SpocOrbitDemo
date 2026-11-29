using SpocOrbit.Platform.Application.Models.Billing;

namespace SpocOrbit.Platform.Application.Ports.Out;

/// <summary>BE-FIX-BILL-001: checkout sessions, de-duplicated provider events and the subscription write path.</summary>
public interface IBillingRepository
{
    /// <summary>Tenant-scoped lookup: another organization's session is simply not found.</summary>
    Task<CheckoutSessionRow?> GetSessionAsync(Guid organizationId, Guid sessionId, CancellationToken ct = default);

    /// <summary>System lookup used by webhook processing (the event carries no tenant).</summary>
    Task<CheckoutSessionRow?> GetSessionByProviderIdAsync(string provider, string providerSessionId, CancellationToken ct = default);

    Task<CheckoutSessionRow?> GetSessionByIdempotencyKeyAsync(Guid organizationId, Guid userId, string idempotencyKey, CancellationToken ct = default);

    /// <summary>The organization's newest still-open, unexpired session (any plan), or null.</summary>
    Task<CheckoutSessionRow?> GetOpenSessionAsync(Guid organizationId, DateTimeOffset now, CancellationToken ct = default);

    /// <summary>Returns false when a unique index rejected the row (a concurrent insert won).</summary>
    Task<bool> TryInsertSessionAsync(CheckoutSessionRow row, CancellationToken ct = default);

    /// <summary>DG-FIX-BILL-003: atomically moves an Open session to Cancelled. False when it was no longer Open (e.g. already paid).</summary>
    Task<bool> TryCancelOpenSessionAsync(Guid organizationId, Guid sessionId, CancellationToken ct = default);

    Task SetSessionStatusAsync(Guid sessionId, string status, DateTimeOffset? completedAt, CancellationToken ct = default);

    /// <summary>Records the event. True when it must be processed (new, or received earlier but never completed); false for a processed duplicate.</summary>
    Task<bool> TryClaimEventAsync(string provider, string eventId, string eventType, DateTimeOffset now, CancellationToken ct = default);

    Task CompleteEventAsync(string provider, string eventId, string outcome, DateTimeOffset now, CancellationToken ct = default);

    Task<string?> GetProviderCustomerIdAsync(Guid organizationId, CancellationToken ct = default);

    /// <summary>BE-BILL-002: Open -> PaymentVerified, recording the provider payment id. No-op unless the session is Open.</summary>
    Task MarkSessionPaymentVerifiedAsync(Guid sessionId, string paymentId, DateTimeOffset now, CancellationToken ct = default);

    /// <summary>BE-BILL-002: system lookup for reconciliation — Open / PaymentVerified sessions created in [createdAfter, createdBefore].</summary>
    Task<IReadOnlyList<CheckoutSessionRow>> ListSessionsAwaitingConfirmationAsync(string provider, DateTimeOffset createdAfter,
        DateTimeOffset createdBefore, int limit, CancellationToken ct = default);

    /// <summary>Creates or updates the organization's subscription. Returns the previous plan id (null if it had no subscription).
    /// BILL-XXX: also clears a scheduled cancellation (a new purchase or plan change supersedes it).</summary>
    Task<Guid?> ApplyPlanAsync(Guid organizationId, Guid planId, int status, DateTimeOffset periodStart, DateTimeOffset periodEnd,
        string? customerId, string? subscriptionId, DateTimeOffset now, CancellationToken ct = default);

    Task<SubscriptionRow?> FindSubscriptionByProviderAsync(string? customerId, string? subscriptionId, CancellationToken ct = default);

    Task SetSubscriptionStatusAsync(Guid subscriptionId, int status, DateTimeOffset? periodEnd, DateTimeOffset now, CancellationToken ct = default);

    /// <summary>BILL-XXX: sets cancel-at-period-end on the organization's live subscription. False when it was already
    /// scheduled, ended or belongs to another organization (nothing changed).</summary>
    Task<bool> TryScheduleCancellationAsync(Guid organizationId, Guid subscriptionId, Guid requestedBy, DateTimeOffset now, CancellationToken ct = default);

    /// <summary>BILL-XXX: clears a scheduled cancellation while the period is still running. False when nothing changed.</summary>
    Task<bool> TryClearCancellationAsync(Guid organizationId, Guid subscriptionId, DateTimeOffset now, CancellationToken ct = default);

    /// <summary>BILL-XXX: system lookup for the expiry pass — each organization's latest live paid subscription that is
    /// cancelled with its period ended, or (when <paramref name="lapsedBefore"/> is set) whose period ended before it.</summary>
    Task<IReadOnlyList<SubscriptionRow>> ListSubscriptionsDueForExpiryAsync(DateTimeOffset now, DateTimeOffset? lapsedBefore, Guid freePlanId,
        int limit, CancellationToken ct = default);

    /// <summary>BILL-XXX: moves the subscription to the Free plan only if it still has the expected plan and period end
    /// (a concurrent upgrade or renewal wins). False when nothing changed.</summary>
    Task<bool> TryExpireSubscriptionAsync(Guid subscriptionId, Guid expectedPlanId, DateTimeOffset expectedPeriodEnd, Guid freePlanId,
        DateTimeOffset now, CancellationToken ct = default);
}
