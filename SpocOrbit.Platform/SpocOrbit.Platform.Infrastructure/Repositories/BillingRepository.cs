using SpocOrbit.Platform.Application.Models.Billing;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Infrastructure.PersistentAdapters.SqlServer;
using Microsoft.Data.SqlClient;

namespace SpocOrbit.Platform.Infrastructure.Repositories;

/// <summary>BE-FIX-BILL-001: Dapper access for checkout sessions, provider events and the subscription write path.
/// Tenant-facing reads filter <c>organization_id</c>; webhook (system) lookups are by provider ids.</summary>
public sealed class BillingRepository : IBillingRepository
{
    private const int UniqueIndexViolation = 2601;
    private const int UniqueConstraintViolation = 2627;

    private const string SessionColumns =
        """
        id AS Id, organization_id AS OrganizationId, plan_code AS PlanCode, billing_interval AS BillingInterval,
        provider AS Provider, provider_session_id AS ProviderSessionId, checkout_url AS CheckoutUrl, status AS Status,
        idempotency_key AS IdempotencyKey, created_by AS CreatedBy, created_at AS CreatedAt, expires_at AS ExpiresAt,
        completed_at AS CompletedAt, provider_customer_id AS ProviderCustomerId, provider_payment_id AS ProviderPaymentId,
        verified_at AS VerifiedAt
        """;

    private readonly DapperDataAccess _db;
    public BillingRepository(DapperDataAccess db) => _db = db;

    public Task<CheckoutSessionRow?> GetSessionAsync(Guid organizationId, Guid sessionId, CancellationToken ct = default) =>
        _db.QuerySingleOrDefaultAsync<CheckoutSessionRow>(
            $"SELECT {SessionColumns} FROM billing_checkout_sessions WHERE id = @sessionId AND organization_id = @organizationId",
            new { sessionId, organizationId }, ct);

    public Task<CheckoutSessionRow?> GetSessionByProviderIdAsync(string provider, string providerSessionId, CancellationToken ct = default) =>
        _db.QuerySingleOrDefaultAsync<CheckoutSessionRow>(
            $"SELECT {SessionColumns} FROM billing_checkout_sessions WHERE provider = @provider AND provider_session_id = @providerSessionId",
            new { provider, providerSessionId }, ct);

    public Task<CheckoutSessionRow?> GetSessionByIdempotencyKeyAsync(Guid organizationId, Guid userId, string idempotencyKey, CancellationToken ct = default) =>
        _db.QuerySingleOrDefaultAsync<CheckoutSessionRow>(
            $"""
            SELECT {SessionColumns} FROM billing_checkout_sessions
            WHERE organization_id = @organizationId AND created_by = @userId AND idempotency_key = @idempotencyKey
            """,
            new { organizationId, userId, idempotencyKey }, ct);

    public Task<CheckoutSessionRow?> GetOpenSessionAsync(Guid organizationId, DateTimeOffset now, CancellationToken ct = default) =>
        _db.QuerySingleOrDefaultAsync<CheckoutSessionRow>(
            $"""
            SELECT TOP (1) {SessionColumns} FROM billing_checkout_sessions
            WHERE organization_id = @organizationId AND status IN (N'Open', N'PaymentVerified') AND expires_at > @now
            ORDER BY created_at DESC
            """,
            new { organizationId, now }, ct);

    public async Task<bool> TryInsertSessionAsync(CheckoutSessionRow row, CancellationToken ct = default)
    {
        try
        {
            await _db.ExecuteAsync(
                """
                INSERT INTO billing_checkout_sessions
                    (id, organization_id, plan_code, billing_interval, provider, provider_session_id, checkout_url, status,
                     idempotency_key, created_by, created_at, expires_at, provider_customer_id)
                VALUES
                    (@Id, @OrganizationId, @PlanCode, @BillingInterval, @Provider, @ProviderSessionId, @CheckoutUrl, @Status,
                     @IdempotencyKey, @CreatedBy, @CreatedAt, @ExpiresAt, @ProviderCustomerId)
                """, row, ct);
            return true;
        }
        catch (SqlException ex) when (ex.Number is UniqueIndexViolation or UniqueConstraintViolation)
        {
            return false;
        }
    }

    public async Task<bool> TryCancelOpenSessionAsync(Guid organizationId, Guid sessionId, CancellationToken ct = default) =>
        await _db.ExecuteAsync(
            """
            UPDATE billing_checkout_sessions SET status = N'Cancelled'
            WHERE id = @sessionId AND organization_id = @organizationId AND status = N'Open'
            """, new { sessionId, organizationId }, ct).ConfigureAwait(false) > 0;

    public Task SetSessionStatusAsync(Guid sessionId, string status, DateTimeOffset? completedAt, CancellationToken ct = default) =>
        _db.ExecuteAsync(
            "UPDATE billing_checkout_sessions SET status = @status, completed_at = COALESCE(@completedAt, completed_at) WHERE id = @sessionId",
            new { sessionId, status, completedAt }, ct);

    public async Task<bool> TryClaimEventAsync(string provider, string eventId, string eventType, DateTimeOffset now, CancellationToken ct = default)
    {
        await _db.ExecuteAsync(
            """
            IF NOT EXISTS (SELECT 1 FROM billing_provider_events WHERE provider = @provider AND provider_event_id = @eventId)
            BEGIN
                BEGIN TRY
                    INSERT INTO billing_provider_events (provider, provider_event_id, event_type, received_at)
                    VALUES (@provider, @eventId, @eventType, @now);
                END TRY
                BEGIN CATCH
                    IF ERROR_NUMBER() NOT IN (2601, 2627) THROW;
                END CATCH
            END
            """, new { provider, eventId, eventType, now }, ct);

        var processedAt = await _db.QuerySingleOrDefaultAsync<DateTimeOffset?>(
            "SELECT processed_at FROM billing_provider_events WHERE provider = @provider AND provider_event_id = @eventId",
            new { provider, eventId }, ct);
        return processedAt is null;
    }

    public Task CompleteEventAsync(string provider, string eventId, string outcome, DateTimeOffset now, CancellationToken ct = default) =>
        _db.ExecuteAsync(
            "UPDATE billing_provider_events SET processed_at = @now, outcome = @outcome WHERE provider = @provider AND provider_event_id = @eventId",
            new { provider, eventId, outcome, now }, ct);

    public Task<string?> GetProviderCustomerIdAsync(Guid organizationId, CancellationToken ct = default) =>
        _db.QuerySingleOrDefaultAsync<string?>(
            """
            SELECT TOP (1) provider_customer_id FROM subscriptions
            WHERE organization_id = @organizationId AND provider_customer_id IS NOT NULL
            ORDER BY created_at DESC
            """, new { organizationId }, ct);

    public Task MarkSessionPaymentVerifiedAsync(Guid sessionId, string paymentId, DateTimeOffset now, CancellationToken ct = default) =>
        _db.ExecuteAsync(
            """
            UPDATE billing_checkout_sessions
            SET status = N'PaymentVerified', provider_payment_id = @paymentId, verified_at = @now
            WHERE id = @sessionId AND status = N'Open'
            """, new { sessionId, paymentId, now }, ct);

    public Task<IReadOnlyList<CheckoutSessionRow>> ListSessionsAwaitingConfirmationAsync(string provider, DateTimeOffset createdAfter,
        DateTimeOffset createdBefore, int limit, CancellationToken ct = default) =>
        _db.QueryAsync<CheckoutSessionRow>(
            $"""
            SELECT TOP (@limit) {SessionColumns} FROM billing_checkout_sessions
            WHERE provider = @provider AND status IN (N'Open', N'PaymentVerified')
              AND created_at >= @createdAfter AND created_at <= @createdBefore
            ORDER BY created_at
            """, new { provider, createdAfter, createdBefore, limit }, ct);

    public Task<Guid?> ApplyPlanAsync(Guid organizationId, Guid planId, int status, DateTimeOffset periodStart, DateTimeOffset periodEnd,
        string? customerId, string? subscriptionId, DateTimeOffset now, CancellationToken ct = default) =>
        // One batch: read the previous plan, then update the latest row or insert the first one.
        _db.QuerySingleOrDefaultAsync<Guid?>(
            """
            DECLARE @subscriptionRowId UNIQUEIDENTIFIER, @previousPlanId UNIQUEIDENTIFIER;
            SELECT TOP (1) @subscriptionRowId = id, @previousPlanId = plan_id
            FROM subscriptions WHERE organization_id = @organizationId ORDER BY created_at DESC;

            IF @subscriptionRowId IS NULL
                INSERT INTO subscriptions (id, organization_id, plan_id, status, current_period_start, current_period_end,
                                           provider_customer_id, provider_subscription_id, created_at, updated_at)
                VALUES (NEWID(), @organizationId, @planId, @status, @periodStart, @periodEnd, @customerId, @subscriptionId, @now, @now);
            ELSE
                UPDATE subscriptions
                SET plan_id = @planId, status = @status, current_period_start = @periodStart, current_period_end = @periodEnd,
                    provider_customer_id = COALESCE(@customerId, provider_customer_id),
                    provider_subscription_id = COALESCE(@subscriptionId, provider_subscription_id),
                    -- BILL-XXX: a new purchase / plan change supersedes a scheduled cancellation.
                    cancel_at_period_end = 0, cancel_requested_at = NULL, cancel_requested_by = NULL,
                    updated_at = @now
                WHERE id = @subscriptionRowId;

            SELECT @previousPlanId;
            """,
            new { organizationId, planId, status, periodStart, periodEnd, customerId, subscriptionId, now }, ct);

    public Task<SubscriptionRow?> FindSubscriptionByProviderAsync(string? customerId, string? subscriptionId, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(customerId) && string.IsNullOrWhiteSpace(subscriptionId))
            return Task.FromResult<SubscriptionRow?>(null);

        return _db.QuerySingleOrDefaultAsync<SubscriptionRow>(
            """
            SELECT TOP (1) id AS Id, organization_id AS OrganizationId, plan_id AS PlanId,
                   status AS Status, current_period_end AS CurrentPeriodEnd
            FROM subscriptions
            WHERE (@subscriptionId IS NOT NULL AND provider_subscription_id = @subscriptionId)
               OR (@customerId IS NOT NULL AND provider_customer_id = @customerId)
            ORDER BY created_at DESC
            """, new { customerId, subscriptionId }, ct);
    }

    public Task SetSubscriptionStatusAsync(Guid subscriptionId, int status, DateTimeOffset? periodEnd, DateTimeOffset now, CancellationToken ct = default) =>
        _db.ExecuteAsync(
            """
            UPDATE subscriptions
            SET status = @status, current_period_end = COALESCE(@periodEnd, current_period_end), updated_at = @now
            WHERE id = @subscriptionId
            """, new { subscriptionId, status, periodEnd, now }, ct);

    // ---- BILL-XXX: scheduled cancellation and expiry. Live statuses are Trialing(0), Active(1), PastDue(2). ----

    public async Task<bool> TryScheduleCancellationAsync(Guid organizationId, Guid subscriptionId, Guid requestedBy, DateTimeOffset now, CancellationToken ct = default) =>
        await _db.ExecuteAsync(
            """
            UPDATE subscriptions
            SET cancel_at_period_end = 1, cancel_requested_at = @now, cancel_requested_by = @requestedBy, updated_at = @now
            WHERE id = @subscriptionId AND organization_id = @organizationId
              AND cancel_at_period_end = 0 AND status IN (0, 1, 2) AND current_period_end > @now
            """, new { organizationId, subscriptionId, requestedBy, now }, ct).ConfigureAwait(false) == 1;

    public async Task<bool> TryClearCancellationAsync(Guid organizationId, Guid subscriptionId, DateTimeOffset now, CancellationToken ct = default) =>
        await _db.ExecuteAsync(
            """
            UPDATE subscriptions
            SET cancel_at_period_end = 0, cancel_requested_at = NULL, cancel_requested_by = NULL, updated_at = @now
            WHERE id = @subscriptionId AND organization_id = @organizationId
              AND cancel_at_period_end = 1 AND status IN (0, 1, 2) AND current_period_end > @now
            """, new { organizationId, subscriptionId, now }, ct).ConfigureAwait(false) == 1;

    public Task<IReadOnlyList<SubscriptionRow>> ListSubscriptionsDueForExpiryAsync(DateTimeOffset now, DateTimeOffset? lapsedBefore, Guid freePlanId,
        int limit, CancellationToken ct = default) =>
        // READPAST skips rows another instance is updating; the guarded update in TryExpireSubscriptionAsync is what makes it safe.
        _db.QueryAsync<SubscriptionRow>(
            """
            SELECT TOP (@limit) s.id AS Id, s.organization_id AS OrganizationId, s.plan_id AS PlanId, s.status AS Status,
                   s.current_period_end AS CurrentPeriodEnd, s.cancel_at_period_end AS CancelAtPeriodEnd,
                   s.cancel_requested_at AS CancelRequestedAt
            FROM subscriptions s WITH (READPAST)
            WHERE s.status IN (0, 1, 2) AND s.plan_id <> @freePlanId
              AND ((s.cancel_at_period_end = 1 AND s.current_period_end <= @now)
                   OR (@lapsedBefore IS NOT NULL AND s.current_period_end <= @lapsedBefore))
              AND s.id = (SELECT TOP (1) l.id FROM subscriptions l WHERE l.organization_id = s.organization_id ORDER BY l.created_at DESC)
            ORDER BY s.current_period_end
            """, new { now, lapsedBefore, freePlanId, limit }, ct);

    public async Task<bool> TryExpireSubscriptionAsync(Guid subscriptionId, Guid expectedPlanId, DateTimeOffset expectedPeriodEnd, Guid freePlanId,
        DateTimeOffset now, CancellationToken ct = default) =>
        // Same shape as the Stripe cancellation path: Free, Active, period [now, now]. Usage counters are not touched.
        await _db.ExecuteAsync(
            """
            UPDATE subscriptions
            SET plan_id = @freePlanId, status = 1, current_period_start = @now, current_period_end = @now,
                cancel_at_period_end = 0, canceled_at = @now, updated_at = @now
            WHERE id = @subscriptionId AND plan_id = @expectedPlanId AND current_period_end = @expectedPeriodEnd
              AND status IN (0, 1, 2)
            """, new { subscriptionId, expectedPlanId, expectedPeriodEnd, freePlanId, now }, ct).ConfigureAwait(false) == 1;
}
