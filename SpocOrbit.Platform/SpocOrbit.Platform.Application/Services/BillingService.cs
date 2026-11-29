using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Models.Billing;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Domain.Abstractions;
using SpocOrbit.Platform.Domain.Constants;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Domain.Exceptions;
using Microsoft.Extensions.Logging;

namespace SpocOrbit.Platform.Application.Services;

/// <summary>
/// BE-FIX-BILL-001: Owner-only upgrade through provider-hosted checkout. Prices and return URLs are resolved on the
/// server; the subscription changes only from a verified provider event or a server-side session lookup.
/// Every failure is a <see cref="BillingException"/> with a stable code. No payment details are logged.
/// </summary>
public sealed class BillingService : IBillingService
{
    private const string IntervalMonth = "Month";
    private const int MaxIdempotencyKeyLength = 100;
    private static readonly TimeSpan SessionTtl = TimeSpan.FromMinutes(30);

    private const string OutcomeApplied = "Applied";
    private const string OutcomeIgnored = "Ignored";
    private const string OutcomeDuplicate = "Duplicate";
    private const string OutcomeOrgMismatch = "OrgMismatch";

    // BILL-XXX: cancellation response statuses.
    private const string StatusCancellationScheduled = "cancellation_scheduled";
    private const string StatusActive = "active";

    // BE-BILL-002: how long a verified payment waits for the webhook before the status endpoint asks the provider itself.
    private static readonly TimeSpan WebhookGrace = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan ReconcileLookback = TimeSpan.FromDays(2);
    private static readonly TimeSpan NotActiveAlertAfter = TimeSpan.FromMinutes(30);

    // Limits shown in the upgrade preview: (feature code, label).
    private static readonly (string Code, string Label)[] PreviewLimits =
    {
        (FeatureCodes.MaxWebsites, "Websites"),
        (FeatureCodes.MaxPagesPerWebsite, "Pages per website"),
        (FeatureCodes.MaxTeamMembers, "Team members"),
        (FeatureCodes.MonthlyScans, "Scans / month")
    };

    private readonly IBillingRepository _billing;
    private readonly IPlanRepository _plans;
    private readonly IBillingProvider _provider;
    private readonly IUsageRepository _usage;
    private readonly IClock _clock;
    private readonly BillingOptions _options;
    private readonly ILogger<BillingService> _logger;

    public BillingService(IBillingRepository billing, IPlanRepository plans, IBillingProvider provider, IUsageRepository usage,
        IClock clock, BillingOptions options, ILogger<BillingService> logger)
    {
        _billing = billing;
        _plans = plans;
        _provider = provider;
        _usage = usage;
        _clock = clock;
        _options = options;
        _logger = logger;
    }

    /// <summary>BE-BILL-002: non-null when the active provider bills through an in-page subscription Checkout (Razorpay).</summary>
    private ISubscriptionBillingProvider? Subs => _provider as ISubscriptionBillingProvider;

    public async Task<UpgradePreviewResponse> PreviewUpgradeAsync(BillingActor actor, string planCode, string? interval, CancellationToken ct = default)
    {
        EnsureOwner(actor);
        var normalizedInterval = NormalizeInterval(interval);

        var (target, targetPlan, currentCode, currentPlan) = await ResolveUpgradeAsync(actor.OrganizationId, planCode, ct).ConfigureAwait(false);
        var priceId = GetPriceId(target, targetPlan, normalizedInterval);
        EnsureProviderConfigured();

        // The amount shown is the amount the provider will charge; a mismatch with the plan table is flagged, not hidden.
        // BE-BILL-002: Razorpay charges the plans-table price (the server creates the order), so there is nothing to look up.
        var price = Subs is null
            ? await _provider.GetPriceAsync(priceId, ct).ConfigureAwait(false)
            : new ProviderPrice(targetPlan.MonthlyPrice, targetPlan.Currency, IntervalMonth);
        if (price.Amount != targetPlan.MonthlyPrice || !string.Equals(price.Currency, targetPlan.Currency, StringComparison.OrdinalIgnoreCase))
        {
            _logger.LogWarning("Billing.Price.Mismatch plan={Plan} providerAmount={ProviderAmount} providerCurrency={ProviderCurrency} planAmount={PlanAmount} planCurrency={PlanCurrency}",
                target, price.Amount, price.Currency, targetPlan.MonthlyPrice, targetPlan.Currency);
        }

        var currentFeatures = await _plans.GetFeaturesForPlanAsync(currentPlan.Id, ct).ConfigureAwait(false);
        var targetFeatures = await _plans.GetFeaturesForPlanAsync(targetPlan.Id, ct).ConfigureAwait(false);
        var changes = PreviewLimits
            .Select(l => new UpgradeChange(l.Label, LimitOf(currentFeatures, l.Code), LimitOf(targetFeatures, l.Code)))
            .ToList();

        return new UpgradePreviewResponse(currentCode.ToString().ToUpperInvariant(), target.ToString().ToUpperInvariant(),
            price.Amount, price.Currency, IntervalMonth, null, true, changes, _provider.Name, "NewSubscription");
    }

    public async Task<CheckoutSessionResponse> CreateCheckoutSessionAsync(BillingActor actor, CheckoutSessionInput input, CancellationToken ct = default)
    {
        EnsureOwner(actor);
        var key = input.IdempotencyKey?.Trim();
        if (string.IsNullOrEmpty(key))
            throw new BillingException(428, BillingErrorCodes.IdempotencyKeyRequired, "An Idempotency-Key header is required.");
        var interval = NormalizeInterval(input.Interval);

        // Same key => same session (replay), but only for the same request.
        var replay = await _billing.GetSessionByIdempotencyKeyAsync(actor.OrganizationId, actor.UserId, key, ct).ConfigureAwait(false);
        if (replay is not null)
        {
            if (!SamePlan(replay.PlanCode, input.PlanCode))
                throw new BillingException(422, BillingErrorCodes.IdempotencyKeyReused, "This Idempotency-Key was already used for a different plan.");
            return await ToResponseAsync(replay, null, actor, ct).ConfigureAwait(false);
        }

        var (target, targetPlan, currentCode, _) = await ResolveUpgradeAsync(actor.OrganizationId, input.PlanCode, ct).ConfigureAwait(false);
        var priceId = GetPriceId(target, targetPlan, interval);
        EnsureProviderConfigured();
        EnsureReturnUrlConfigured();
        EnsureSelfServeEnabled();

        var now = _clock.UtcNow;
        var open = await _billing.GetOpenSessionAsync(actor.OrganizationId, now, ct).ConfigureAwait(false);
        if (open is not null)
        {
            if (SamePlan(open.PlanCode, target.ToString()))
                return await ToResponseAsync(open, null, actor, ct).ConfigureAwait(false);
            // DG-FIX-BILL-003: an abandoned (unpaid) Open session must not block choosing another plan. A PaymentVerified one still does.
            if (open.Status != CheckoutSessionStatus.Open.ToString()
                || !await _billing.TryCancelOpenSessionAsync(actor.OrganizationId, open.Id, ct).ConfigureAwait(false))
                throw ChangeInProgress(open);
            _logger.LogInformation("Billing.Checkout.Superseded org={OrganizationId} from={From} to={To}", actor.OrganizationId, open.PlanCode, target);
        }

        var sessionId = Guid.NewGuid();
        // BE-BILL-002: Razorpay Orders need no customer; the amount below is the plans-table price, never a client value.
        var customerId = Subs is not null
            ? null
            : await _billing.GetProviderCustomerIdAsync(actor.OrganizationId, ct).ConfigureAwait(false);
        var returnBase = _options.ReturnBaseUrl.TrimEnd('/');
        var providerSession = await _provider.CreateCheckoutSessionAsync(new ProviderCheckoutRequest(
            sessionId, actor.OrganizationId, target.ToString().ToUpperInvariant(), priceId, customerId,
            $"{returnBase}/settings/billing?checkout=success&session={sessionId}",
            $"{returnBase}/settings/billing?checkout=cancelled&session={sessionId}",
            now.Add(SessionTtl), $"dg-{actor.OrganizationId:N}-{actor.UserId:N}-{key}", actor.Email,
            targetPlan.MonthlyPrice, targetPlan.Currency), ct).ConfigureAwait(false);

        var row = new CheckoutSessionRow
        {
            Id = sessionId,
            OrganizationId = actor.OrganizationId,
            PlanCode = target.ToString().ToUpperInvariant(),
            BillingInterval = interval,
            Provider = _provider.Name,
            ProviderSessionId = providerSession.ProviderSessionId,
            CheckoutUrl = providerSession.Url,
            Status = CheckoutSessionStatus.Open.ToString(),
            IdempotencyKey = key,
            CreatedBy = actor.UserId,
            CreatedAt = now,
            ExpiresAt = providerSession.ExpiresAt,
            ProviderCustomerId = providerSession.CustomerId ?? customerId
        };

        if (!await _billing.TryInsertSessionAsync(row, ct).ConfigureAwait(false))
        {
            // A concurrent request with the same key (or session) won the insert: return its session.
            var winner = await _billing.GetSessionByIdempotencyKeyAsync(actor.OrganizationId, actor.UserId, key, ct).ConfigureAwait(false);
            if (winner is not null && SamePlan(winner.PlanCode, row.PlanCode))
                return await ToResponseAsync(winner, null, actor, ct).ConfigureAwait(false);
            throw new BillingException(409, BillingErrorCodes.ChangeInProgress, "A plan change is already in progress.");
        }

        await _usage.AddEventAsync(actor.OrganizationId, "billing.checkout_started", 0, actor.UserId,
            $"{currentCode.ToString().ToUpperInvariant()}->{row.PlanCode}", ct).ConfigureAwait(false);
        _logger.LogInformation("Billing.Checkout.Created org={OrganizationId} from={From} to={To}", actor.OrganizationId, currentCode, target);
        if (Subs is not null)
        {
            BillingMetrics.RecordSubscriptionCreated(row.PlanCode);
            _logger.LogInformation("Billing.Razorpay.SubscriptionCreated org={OrganizationId} plan={Plan}", actor.OrganizationId, row.PlanCode);
        }

        return await ToResponseAsync(row, null, actor, ct).ConfigureAwait(false);
    }

    public async Task<CheckoutSessionResponse> GetCheckoutSessionAsync(BillingActor actor, Guid sessionId, CancellationToken ct = default)
    {
        EnsureOwner(actor);
        var row = await _billing.GetSessionAsync(actor.OrganizationId, sessionId, ct).ConfigureAwait(false)
                  ?? throw new NotFoundException("Checkout session not found.");

        if (ShouldRefresh(row))
        {
            await TryRefreshFromProviderAsync(row, ct).ConfigureAwait(false);
            row = await _billing.GetSessionAsync(actor.OrganizationId, sessionId, ct).ConfigureAwait(false) ?? row;
        }

        SubscriptionSummary? subscription = null;
        if (row.Status == CheckoutSessionStatus.Completed.ToString())
        {
            var sub = await _plans.GetActiveSubscriptionAsync(actor.OrganizationId, ct).ConfigureAwait(false);
            var plan = sub is null ? null : await _plans.GetByIdAsync(sub.PlanId, ct).ConfigureAwait(false);
            if (sub is not null && plan is not null)
                subscription = new SubscriptionSummary(((PlanCode)plan.Code).ToString().ToUpperInvariant(), ((SubscriptionStatus)sub.Status).ToString(), sub.CurrentPeriodEnd);
        }

        return await ToResponseAsync(row, subscription, actor, ct).ConfigureAwait(false);
    }

    public async Task CancelCheckoutSessionAsync(BillingActor actor, Guid sessionId, CancellationToken ct = default)
    {
        EnsureOwner(actor);
        var row = await _billing.GetSessionAsync(actor.OrganizationId, sessionId, ct).ConfigureAwait(false)
                  ?? throw new NotFoundException("Checkout session not found.");
        if (!await _billing.TryCancelOpenSessionAsync(actor.OrganizationId, row.Id, ct).ConfigureAwait(false))
            return; // already Completed/PaymentVerified/Expired/Cancelled: nothing to close
        await _usage.AddEventAsync(actor.OrganizationId, "billing.checkout_failed", 0, actor.UserId, "Cancelled", ct).ConfigureAwait(false);
        _logger.LogInformation("Billing.Checkout.Cancelled org={OrganizationId} to={To}", actor.OrganizationId, row.PlanCode);
    }

    public async Task<VerifyPaymentResponse> VerifyCheckoutPaymentAsync(BillingActor actor, Guid sessionId, VerifyPaymentInput input, CancellationToken ct = default)
    {
        EnsureOwner(actor);
        var subs = Subs ?? throw new NotFoundException("Unknown billing provider.");
        var row = await _billing.GetSessionAsync(actor.OrganizationId, sessionId, ct).ConfigureAwait(false)
                  ?? throw new NotFoundException("Checkout session not found.");
        if (!string.Equals(row.Provider, _provider.Name, StringComparison.OrdinalIgnoreCase))
            throw new NotFoundException("Checkout session not found.");

        // The order id the browser reports must be the one this server created for the session.
        var valid = string.Equals(input.OrderId, row.ProviderSessionId, StringComparison.Ordinal)
                    && subs.VerifyPayment(input.PaymentId, input.OrderId, input.Signature);
        if (!valid)
        {
            BillingMetrics.RecordSignatureInvalid("checkout");
            await _usage.AddEventAsync(actor.OrganizationId, "billing.payment_signature_invalid", 0, actor.UserId, row.PlanCode, ct).ConfigureAwait(false);
            _logger.LogWarning("Billing.Payment.SignatureInvalid org={OrganizationId}", actor.OrganizationId);
            throw new BillingException(400, BillingErrorCodes.PaymentSignatureInvalid, "The payment could not be verified.");
        }

        var status = row.Status;
        if (status == CheckoutSessionStatus.Open.ToString())
        {
            await _billing.MarkSessionPaymentVerifiedAsync(row.Id, input.PaymentId, _clock.UtcNow, ct).ConfigureAwait(false);
            status = CheckoutSessionStatus.PaymentVerified.ToString();
            BillingMetrics.RecordPaymentVerified();
            await _usage.AddEventAsync(actor.OrganizationId, "billing.payment_verified", 0, actor.UserId, row.PlanCode, ct).ConfigureAwait(false);
            _logger.LogInformation("Billing.Razorpay.PaymentVerified org={OrganizationId}", actor.OrganizationId);
        }

        // Verifying only proves the customer completed payment; the plan is still the old one until the provider confirms.
        var subscriptionStatus = status == CheckoutSessionStatus.Completed.ToString() ? "Active" : "Pending";
        return new VerifyPaymentResponse(row.Id, status, subscriptionStatus);
    }

    public async Task<WebhookResult> ProcessWebhookAsync(string provider, string payload, string? signatureHeader, string? eventId = null, CancellationToken ct = default)
    {
        if (!string.Equals(provider, _provider.Name, StringComparison.OrdinalIgnoreCase))
            throw new NotFoundException("Unknown billing provider.");

        BillingProviderEvent evt;
        try
        {
            evt = Subs is { } subs
                ? subs.VerifyWebhook(payload, signatureHeader, eventId)
                : _provider.VerifyWebhook(payload, signatureHeader);
        }
        catch (BillingException ex) when (ex.Code == BillingErrorCodes.InvalidSignature)
        {
            BillingMetrics.RecordSignatureInvalid("webhook");
            _logger.LogWarning("Billing.Webhook.SignatureInvalid provider={Provider}", provider);
            throw;
        }

        var now = _clock.UtcNow;
        if (!await _billing.TryClaimEventAsync(_provider.Name, evt.EventId, evt.Type, now, ct).ConfigureAwait(false))
            return new WebhookResult(OutcomeDuplicate);

        var outcome = await ApplyEventAsync(evt, ct).ConfigureAwait(false);
        await _billing.CompleteEventAsync(_provider.Name, evt.EventId, outcome, _clock.UtcNow, ct).ConfigureAwait(false);
        BillingMetrics.RecordWebhook(evt.Type, outcome);
        _logger.LogInformation("Billing.Webhook.Processed type={EventType} outcome={Outcome}", evt.Type, outcome);
        return new WebhookResult(outcome);
    }

    public async Task<int> ReconcilePendingAsync(TimeSpan minAge, int batchSize, CancellationToken ct = default)
    {
        if (Subs is null || !_provider.IsConfigured)
            return 0;

        var now = _clock.UtcNow;
        var pending = await _billing.ListSessionsAwaitingConfirmationAsync(_provider.Name, now - ReconcileLookback, now - minAge, batchSize, ct).ConfigureAwait(false);
        foreach (var row in pending)
        {
            await TryRefreshFromProviderAsync(row, ct).ConfigureAwait(false);

            var after = await _billing.GetSessionAsync(row.OrganizationId, row.Id, ct).ConfigureAwait(false);
            if (after is not null && after.Status is nameof(CheckoutSessionStatus.Open) or nameof(CheckoutSessionStatus.PaymentVerified)
                && now - after.CreatedAt >= NotActiveAlertAfter)
            {
                _logger.LogWarning("Billing.Reconcile.NotActive org={OrganizationId} session={SessionId} status={Status}", after.OrganizationId, after.Id, after.Status);
            }
        }
        return pending.Count;
    }

    public async Task<SubscriptionCancellationResponse> CancelSubscriptionAsync(BillingActor actor, CancellationToken ct = default)
    {
        EnsureOwner(actor);
        var now = _clock.UtcNow;
        var (sub, plan) = await GetLivePaidSubscriptionAsync(actor.OrganizationId, now, ct).ConfigureAwait(false);
        if (sub.CancelAtPeriodEnd)
            throw CancelAlreadyScheduled();

        // A purchase in flight would re-activate the plan right after the cancellation; finish or abandon it first.
        var open = await _billing.GetOpenSessionAsync(actor.OrganizationId, now, ct).ConfigureAwait(false);
        if (open is not null)
            throw ChangeInProgress(open);

        // Conditional update: a concurrent or repeated request changes nothing and gets the same 409.
        if (!await _billing.TryScheduleCancellationAsync(actor.OrganizationId, sub.Id, actor.UserId, now, ct).ConfigureAwait(false))
            throw CancelAlreadyScheduled();

        var planCode = ((PlanCode)plan.Code).ToString().ToUpperInvariant();
        await _usage.AddEventAsync(actor.OrganizationId, "billing.cancel_scheduled", 0, actor.UserId, planCode, ct).ConfigureAwait(false);
        _logger.LogInformation("Billing.Subscription.CancelScheduled org={OrganizationId} plan={Plan} accessUntil={AccessUntil}",
            actor.OrganizationId, planCode, sub.CurrentPeriodEnd);
        return new SubscriptionCancellationResponse(StatusCancellationScheduled, planCode, sub.CurrentPeriodEnd, sub.CurrentPeriodEnd);
    }

    public async Task<SubscriptionCancellationResponse> ResumeSubscriptionAsync(BillingActor actor, CancellationToken ct = default)
    {
        EnsureOwner(actor);
        var now = _clock.UtcNow;
        var (sub, plan) = await GetLivePaidSubscriptionAsync(actor.OrganizationId, now, ct).ConfigureAwait(false);
        if (!sub.CancelAtPeriodEnd
            || !await _billing.TryClearCancellationAsync(actor.OrganizationId, sub.Id, now, ct).ConfigureAwait(false))
            throw new BillingException(409, BillingErrorCodes.CancelNotScheduled, "No cancellation is scheduled for this subscription.");

        var planCode = ((PlanCode)plan.Code).ToString().ToUpperInvariant();
        await _usage.AddEventAsync(actor.OrganizationId, "billing.cancel_resumed", 0, actor.UserId, planCode, ct).ConfigureAwait(false);
        _logger.LogInformation("Billing.Subscription.Resumed org={OrganizationId} plan={Plan}", actor.OrganizationId, planCode);
        return new SubscriptionCancellationResponse(StatusActive, planCode, null, sub.CurrentPeriodEnd);
    }

    public async Task<int> ExpireDueSubscriptionsAsync(int batchSize, CancellationToken ct = default)
    {
        var now = _clock.UtcNow;
        var lifecycle = _options.Subscription;
        var free = await _plans.GetByCodeAsync((int)PlanCode.Free, ct).ConfigureAwait(false);
        if (free is null)
        {
            _logger.LogError("Billing.Subscription.ExpirySkipped reason={Reason}", "no Free plan in the catalog");
            return 0;
        }

        DateTimeOffset? lapsedBefore = lifecycle.EnforcesLapsedExpiry ? now - lifecycle.LapsedGrace : null;
        var due = await _billing.ListSubscriptionsDueForExpiryAsync(now, lapsedBefore, free.Id, batchSize, ct).ConfigureAwait(false);

        var expired = 0;
        foreach (var row in due)
        {
            try
            {
                var from = await _plans.GetByIdAsync(row.PlanId, ct).ConfigureAwait(false);
                // Guarded on plan + period end, so a re-run or a concurrent upgrade/renewal changes nothing here.
                if (!await _billing.TryExpireSubscriptionAsync(row.Id, row.PlanId, row.CurrentPeriodEnd, free.Id, now, ct).ConfigureAwait(false))
                    continue;

                expired++;
                var fromCode = from is null ? "UNKNOWN" : ((PlanCode)from.Code).ToString().ToUpperInvariant();
                var reason = row.CancelAtPeriodEnd ? "cancelled" : "lapsed";
                await _usage.AddEventAsync(row.OrganizationId, "billing.subscription_expired", 0, null, reason, ct).ConfigureAwait(false);
                await _usage.AddEventAsync(row.OrganizationId, "billing.plan_changed", 0, null, $"{fromCode}->FREE", ct).ConfigureAwait(false);
                _logger.LogInformation("Billing.Subscription.Expired org={OrganizationId} from={From} reason={Reason}", row.OrganizationId, fromCode, reason);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogError(ex, "Billing.Subscription.ExpireFailed org={OrganizationId}", row.OrganizationId);
            }
        }

        // Rollout aid: how many lapsed (never cancelled) paid plans WOULD end once lapsed expiry is switched on.
        if (lifecycle.ExpireLapsedEnabled && lifecycle.ExpireLapsedDryRun)
        {
            var wouldExpire = await _billing.ListSubscriptionsDueForExpiryAsync(now, now - lifecycle.LapsedGrace, free.Id, batchSize, ct).ConfigureAwait(false);
            var lapsed = wouldExpire.Count(r => !r.CancelAtPeriodEnd);
            if (lapsed > 0)
                _logger.LogWarning("Billing.Subscription.ExpiryDryRun lapsed={Count} batch={BatchSize}", lapsed, batchSize);
        }
        return expired;
    }

    /// <summary>Stripe: any Open session. Razorpay: a verified payment whose webhook has not arrived within the grace period.</summary>
    private bool ShouldRefresh(CheckoutSessionRow row)
    {
        if (Subs is null)
            return row.Status == CheckoutSessionStatus.Open.ToString();
        return row.Status == CheckoutSessionStatus.PaymentVerified.ToString()
               && row.VerifiedAt is { } verifiedAt && _clock.UtcNow - verifiedAt >= WebhookGrace;
    }

    /// <summary>A webhook whose notes name a different organization than the stored subscription/session must change nothing.</summary>
    private bool OrgMismatch(BillingProviderEvent evt, Guid storedOrganizationId)
    {
        if (evt.NotesOrganizationId is not { } noted || noted == storedOrganizationId)
            return false;
        _logger.LogError("Billing.Webhook.OrgMismatch type={EventType} stored={StoredOrganizationId}", evt.Type, storedOrganizationId);
        return true;
    }

    private async Task<string> ApplyEventAsync(BillingProviderEvent evt, CancellationToken ct)
    {
        var now = _clock.UtcNow;
        switch (evt.Kind)
        {
            case BillingEventKind.CheckoutCompleted:
            {
                var session = evt.ProviderSessionId is null ? null
                    : await _billing.GetSessionByProviderIdAsync(_provider.Name, evt.ProviderSessionId, ct).ConfigureAwait(false);
                if (session is null || !evt.Paid)
                    return OutcomeIgnored;
                await ApplyCheckoutCompletedAsync(session, evt.CustomerId, evt.SubscriptionId, evt.PeriodEnd, ct).ConfigureAwait(false);
                return OutcomeApplied;
            }
            case BillingEventKind.CheckoutExpired:
            {
                var session = evt.ProviderSessionId is null ? null
                    : await _billing.GetSessionByProviderIdAsync(_provider.Name, evt.ProviderSessionId, ct).ConfigureAwait(false);
                if (session is null || session.Status != CheckoutSessionStatus.Open.ToString())
                    return OutcomeIgnored;
                await MarkSessionExpiredAsync(session, ct).ConfigureAwait(false);
                return OutcomeApplied;
            }
            case BillingEventKind.PaymentFailed:
            {
                // Plan unchanged; only the status moves.
                var sub = await _billing.FindSubscriptionByProviderAsync(evt.CustomerId, evt.SubscriptionId, ct).ConfigureAwait(false);
                if (sub is null)
                    return OutcomeIgnored;
                if (OrgMismatch(evt, sub.OrganizationId))
                    return OutcomeOrgMismatch;
                await _billing.SetSubscriptionStatusAsync(sub.Id, (int)SubscriptionStatus.PastDue, null, now, ct).ConfigureAwait(false);
                await _usage.AddEventAsync(sub.OrganizationId, "billing.payment_failed", 0, null, null, ct).ConfigureAwait(false);
                _logger.LogWarning("Billing.Payment.Failed org={OrganizationId}", sub.OrganizationId);
                return OutcomeApplied;
            }
            case BillingEventKind.InvoicePaid:
            {
                var sub = await _billing.FindSubscriptionByProviderAsync(evt.CustomerId, evt.SubscriptionId, ct).ConfigureAwait(false);
                if (sub is null || await IsStaleRenewalAsync(sub, evt, ct).ConfigureAwait(false))
                    return OutcomeIgnored;
                await _billing.SetSubscriptionStatusAsync(sub.Id, (int)SubscriptionStatus.Active, evt.PeriodEnd, now, ct).ConfigureAwait(false);
                return OutcomeApplied;
            }
            case BillingEventKind.SubscriptionCancelled:
            {
                var sub = await _billing.FindSubscriptionByProviderAsync(evt.CustomerId, evt.SubscriptionId, ct).ConfigureAwait(false);
                if (sub is null)
                    return OutcomeIgnored;
                if (OrgMismatch(evt, sub.OrganizationId))
                    return OutcomeOrgMismatch;
                var free = await _plans.GetByCodeAsync((int)PlanCode.Free, ct).ConfigureAwait(false)
                           ?? throw new NotFoundException("No plan catalog is configured.");
                await _billing.ApplyPlanAsync(sub.OrganizationId, free.Id, (int)SubscriptionStatus.Active, now, now, null, null, now, ct).ConfigureAwait(false);
                await _usage.AddEventAsync(sub.OrganizationId, "billing.plan_changed", 0, null, "->FREE", ct).ConfigureAwait(false);
                await _usage.AddEventAsync(sub.OrganizationId, "billing.subscription_expired", 0, null, "provider", ct).ConfigureAwait(false);
                _logger.LogInformation("Billing.Subscription.Changed org={OrganizationId} to={To}", sub.OrganizationId, PlanCode.Free);
                return OutcomeApplied;
            }
            case BillingEventKind.SubscriptionActive:
            {
                // BE-BILL-002: Razorpay activated / charged. The first one completes the session; later charges renew the period.
                var session = evt.ProviderSessionId is null ? null
                    : await _billing.GetSessionByProviderIdAsync(_provider.Name, evt.ProviderSessionId, ct).ConfigureAwait(false);
                if (session is not null && session.Status != CheckoutSessionStatus.Completed.ToString())
                {
                    if (OrgMismatch(evt, session.OrganizationId))
                        return OutcomeOrgMismatch;
                    await ApplyCheckoutCompletedAsync(session, evt.CustomerId, evt.SubscriptionId, evt.PeriodEnd, ct).ConfigureAwait(false);
                    return OutcomeApplied;
                }

                var sub = await _billing.FindSubscriptionByProviderAsync(evt.CustomerId, evt.SubscriptionId, ct).ConfigureAwait(false);
                if (sub is null)
                    return OutcomeIgnored;
                if (OrgMismatch(evt, sub.OrganizationId))
                    return OutcomeOrgMismatch;
                if (await IsStaleRenewalAsync(sub, evt, ct).ConfigureAwait(false))
                    return OutcomeIgnored;
                await _billing.SetSubscriptionStatusAsync(sub.Id, (int)SubscriptionStatus.Active, evt.PeriodEnd, now, ct).ConfigureAwait(false);
                return OutcomeApplied;
            }
            case BillingEventKind.SessionPaymentFailed:
            {
                // BE-BILL-002: plan unchanged; the session that was waiting on this payment is closed as Failed.
                var session = evt.ProviderSessionId is null ? null
                    : await _billing.GetSessionByProviderIdAsync(_provider.Name, evt.ProviderSessionId, ct).ConfigureAwait(false);
                if (session is null || session.Status is not (nameof(CheckoutSessionStatus.Open) or nameof(CheckoutSessionStatus.PaymentVerified)))
                    return OutcomeIgnored;
                if (OrgMismatch(evt, session.OrganizationId))
                    return OutcomeOrgMismatch;
                await _billing.SetSessionStatusAsync(session.Id, CheckoutSessionStatus.Failed.ToString(), null, ct).ConfigureAwait(false);
                await _usage.AddEventAsync(session.OrganizationId, "billing.checkout_failed", 0, session.CreatedBy, "PaymentFailed", ct).ConfigureAwait(false);
                _logger.LogWarning("Billing.Payment.Failed org={OrganizationId}", session.OrganizationId);
                return OutcomeApplied;
            }
            default:
                return OutcomeIgnored;
        }
    }

    /// <summary>Shared by the webhook and the session-status fallback. Idempotent: a Completed session is a no-op.</summary>
    private async Task ApplyCheckoutCompletedAsync(CheckoutSessionRow session, string? customerId, string? subscriptionId, DateTimeOffset? periodEnd, CancellationToken ct)
    {
        if (session.Status == CheckoutSessionStatus.Completed.ToString())
            return;

        var now = _clock.UtcNow;
        if (!TryParsePlan(session.PlanCode, out var target))
            throw new BillingException(422, BillingErrorCodes.PlanNotFound, "The plan for this checkout no longer exists.");
        var plan = await _plans.GetByCodeAsync((int)target, ct).ConfigureAwait(false)
                   ?? throw new BillingException(422, BillingErrorCodes.PlanNotFound, "The plan for this checkout no longer exists.");

        var (currentCode, _) = await GetCurrentAsync(session.OrganizationId, ct).ConfigureAwait(false);
        if (currentCode > target)
        {
            // A late event for a lower plan must never downgrade the workspace.
            _logger.LogWarning("Billing.Checkout.Stale org={OrganizationId} current={Current} session={Target}", session.OrganizationId, currentCode, target);
            await _billing.SetSessionStatusAsync(session.Id, CheckoutSessionStatus.Completed.ToString(), now, ct).ConfigureAwait(false);
            return;
        }

        var previous = await _billing.ApplyPlanAsync(session.OrganizationId, plan.Id, (int)SubscriptionStatus.Active, now,
            periodEnd ?? now.AddMonths(1), customerId, subscriptionId, now, ct).ConfigureAwait(false);
        await _billing.SetSessionStatusAsync(session.Id, CheckoutSessionStatus.Completed.ToString(), now, ct).ConfigureAwait(false);

        // Audit only when this call actually changed the plan (a concurrent webhook/fallback sees previous == target).
        if (previous != plan.Id)
        {
            var from = currentCode.ToString().ToUpperInvariant();
            await _usage.AddEventAsync(session.OrganizationId, "billing.plan_changed", 0, session.CreatedBy, $"{from}->{session.PlanCode}", ct).ConfigureAwait(false);
            await _usage.AddEventAsync(session.OrganizationId, "billing.checkout_completed", 0, session.CreatedBy, session.PlanCode, ct).ConfigureAwait(false);
            _logger.LogInformation("Billing.Subscription.Changed org={OrganizationId} from={From} to={To}", session.OrganizationId, from, session.PlanCode);
            BillingMetrics.RecordUpgradeCompleted(session.PlanCode);
        }
    }

    private async Task MarkSessionExpiredAsync(CheckoutSessionRow session, CancellationToken ct)
    {
        await _billing.SetSessionStatusAsync(session.Id, CheckoutSessionStatus.Expired.ToString(), null, ct).ConfigureAwait(false);
        await _usage.AddEventAsync(session.OrganizationId, "billing.checkout_failed", 0, session.CreatedBy, "Expired", ct).ConfigureAwait(false);
    }

    /// <summary>Webhook may not have arrived yet: ask the provider server-side. A provider outage here keeps the stored state.</summary>
    private async Task TryRefreshFromProviderAsync(CheckoutSessionRow row, CancellationToken ct)
    {
        if (!_provider.IsConfigured)
            return;
        try
        {
            var remote = await _provider.GetCheckoutSessionAsync(row.ProviderSessionId, ct).ConfigureAwait(false);
            if (remote.State == ProviderSessionState.Complete && remote.Paid)
                await ApplyCheckoutCompletedAsync(row, remote.CustomerId, remote.SubscriptionId, remote.PeriodEnd, ct).ConfigureAwait(false);
            else if (remote.State == ProviderSessionState.Expired)
                await MarkSessionExpiredAsync(row, ct).ConfigureAwait(false);
        }
        catch (BillingException ex)
        {
            _logger.LogWarning("Billing.Checkout.RefreshFailed code={Code}", ex.Code);
        }
    }

    private async Task<(PlanCode Target, PlanRow TargetPlan, PlanCode CurrentCode, PlanRow CurrentPlan)> ResolveUpgradeAsync(Guid organizationId, string planCode, CancellationToken ct)
    {
        if (!TryParsePlan(planCode, out var target))
            throw new BillingException(422, BillingErrorCodes.PlanNotFound, "Unknown plan.");
        var targetPlan = await _plans.GetByCodeAsync((int)target, ct).ConfigureAwait(false);
        if (targetPlan is null || !targetPlan.IsActive)
            throw new BillingException(422, BillingErrorCodes.PlanNotFound, "Unknown plan.");

        var (currentCode, currentPlan) = await GetCurrentAsync(organizationId, ct).ConfigureAwait(false);
        if (target == currentCode)
            throw new BillingException(409, BillingErrorCodes.AlreadyOnPlan, "The workspace is already on this plan.");
        if (target < currentCode)
            throw new BillingException(409, BillingErrorCodes.NotAnUpgrade, "Only upgrades to a higher plan are supported here.");
        return (target, targetPlan, currentCode, currentPlan);
    }

    /// <summary>The plan in effect: the subscribed plan unless it has ended (BILL-XXX: same rule as <see cref="PlanService"/>), else Free.</summary>
    private async Task<(PlanCode Code, PlanRow Plan)> GetCurrentAsync(Guid organizationId, CancellationToken ct)
    {
        var sub = await _plans.GetActiveSubscriptionAsync(organizationId, ct).ConfigureAwait(false);
        PlanRow? plan = sub is not null && !SubscriptionLifecycle.IsTerminal(sub.Status)
            ? await _plans.GetByIdAsync(sub.PlanId, ct).ConfigureAwait(false)
            : null;
        if (plan is not null && SubscriptionLifecycle.HasEnded(sub!, SubscriptionLifecycle.IsPaidPlan(plan), _clock.UtcNow, _options.Subscription))
            plan = null;
        plan ??= await _plans.GetByCodeAsync((int)PlanCode.Free, ct).ConfigureAwait(false)
                 ?? throw new NotFoundException("No plan catalog is configured.");
        return ((PlanCode)plan.Code, plan);
    }

    /// <summary>BUG-BILL-001: the provider price ID for the plan and interval. The client message is generic; what is
    /// missing (plan, interval, configured keys) is logged on the server only.</summary>
    private string GetPriceId(PlanCode target, PlanRow targetPlan, string interval)
    {
        const string ClientMessage = "This plan cannot be purchased online.";
        if (target is PlanCode.Free or PlanCode.Enterprise)
        {
            _logger.LogWarning("Billing.Plan.NotPurchasable plan={Plan} interval={Interval} reason={Reason}", target, interval, "plan is not purchasable online");
            throw new BillingException(422, BillingErrorCodes.PlanNotPurchasable, ClientMessage);
        }

        // BE-BILL-002: Razorpay uses the plans-table price; no provider price id is configured or needed.
        if (Subs is not null)
        {
            if (targetPlan.MonthlyPrice <= 0 || string.IsNullOrWhiteSpace(targetPlan.Currency))
            {
                _logger.LogWarning("Billing.Plan.NotPurchasable plan={Plan} interval={Interval} reason={Reason}", target, interval, "plan has no price");
                throw new BillingException(422, BillingErrorCodes.PlanNotPurchasable, ClientMessage);
            }
            return string.Empty;
        }

        if (!_options.Plans.TryGetValue(target.ToString(), out var configured))
        {
            _logger.LogWarning("Billing.Plan.NotPurchasable plan={Plan} interval={Interval} reason={Reason} configuredPlans={ConfiguredPlans}",
                target, interval, "no Billing:Plans entry", string.Join(",", _options.Plans.Keys));
            throw new BillingException(422, BillingErrorCodes.PlanNotPurchasable, ClientMessage);
        }

        var priceId = string.Equals(interval, "Year", StringComparison.OrdinalIgnoreCase)
            ? configured.ProviderPriceIdYearly
            : configured.ProviderPriceIdMonthly;
        if (string.IsNullOrWhiteSpace(priceId))
        {
            _logger.LogWarning("Billing.Plan.NotPurchasable plan={Plan} interval={Interval} reason={Reason}", target, interval, "no provider price ID for interval");
            throw new BillingException(422, BillingErrorCodes.PlanNotPurchasable, ClientMessage);
        }
        return priceId;
    }

    /// <summary>BILL-XXX: the organization's paid subscription that is still in effect; 409 when there is none or its period is over.</summary>
    private async Task<(SubscriptionRow Sub, PlanRow Plan)> GetLivePaidSubscriptionAsync(Guid organizationId, DateTimeOffset now, CancellationToken ct)
    {
        var sub = await _plans.GetActiveSubscriptionAsync(organizationId, ct).ConfigureAwait(false);
        var plan = sub is null ? null : await _plans.GetByIdAsync(sub.PlanId, ct).ConfigureAwait(false);
        if (sub is null || plan is null || !SubscriptionLifecycle.IsPaidPlan(plan))
            throw new BillingException(409, BillingErrorCodes.NotCancellable, "There is no paid subscription to cancel.");
        if (SubscriptionLifecycle.IsTerminal(sub.Status) || now >= sub.CurrentPeriodEnd)
            throw new BillingException(409, BillingErrorCodes.SubscriptionEnded, "This subscription has already ended. Choose a plan to subscribe again.");
        return (sub, plan);
    }

    /// <summary>BILL-XXX: a renewal/activation event must not revive a subscription that already fell back to Free or ended,
    /// and an out-of-order event for an older (or the same) period must not move the status.</summary>
    private async Task<bool> IsStaleRenewalAsync(SubscriptionRow sub, BillingProviderEvent evt, CancellationToken ct)
    {
        if (SubscriptionLifecycle.IsTerminal(sub.Status))
            return true;
        var plan = await _plans.GetByIdAsync(sub.PlanId, ct).ConfigureAwait(false);
        if (plan is null || !SubscriptionLifecycle.IsPaidPlan(plan))
            return true;
        return evt.PeriodEnd is { } periodEnd && periodEnd <= sub.CurrentPeriodEnd;
    }

    private static BillingException CancelAlreadyScheduled() =>
        new(409, BillingErrorCodes.CancelAlreadyScheduled, "Cancellation is already scheduled for the end of the billing period.");

    private void EnsureProviderConfigured()
    {
        if (!_provider.IsConfigured)
            throw new BillingException(503, BillingErrorCodes.ProviderNotConfigured, "Online upgrades are not available right now.");
    }

    /// <summary>Only checkout creation builds return URLs; the preview does not need them.</summary>
    private void EnsureReturnUrlConfigured()
    {
        // BE-BILL-002: Razorpay Checkout runs in-page and has no return URLs.
        if (Subs is null && string.IsNullOrWhiteSpace(_options.ReturnBaseUrl))
            throw new BillingException(503, BillingErrorCodes.ProviderNotConfigured, "Online upgrades are not available right now.");
    }

    private void EnsureSelfServeEnabled()
    {
        if (!_options.SelfServeUpgrade.Enabled)
            throw new BillingException(503, BillingErrorCodes.ProviderNotConfigured, "Online upgrades are not available right now.");
    }

    private static void EnsureOwner(BillingActor actor)
    {
        if (!actor.IsOwner)
            throw new BillingException(403, BillingErrorCodes.OwnerRequired, "Only the workspace Owner can change the plan.");
    }

    private static string NormalizeInterval(string? interval)
    {
        if (string.IsNullOrWhiteSpace(interval) || string.Equals(interval, IntervalMonth, StringComparison.OrdinalIgnoreCase))
            return IntervalMonth;
        throw new BillingException(422, BillingErrorCodes.PlanNotPurchasable, "Only monthly billing is available.");
    }

    private static bool TryParsePlan(string? value, out PlanCode plan)
    {
        plan = default;
        return !string.IsNullOrWhiteSpace(value)
               && !int.TryParse(value, out _)
               && Enum.TryParse(value, true, out plan)
               && Enum.IsDefined(plan);
    }

    private static bool SamePlan(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    private static long? LimitOf(IReadOnlyList<PlanFeatureRow> features, string code)
    {
        var f = features.FirstOrDefault(x => string.Equals(x.FeatureCode, code, StringComparison.OrdinalIgnoreCase));
        return f?.IsEnabled == true ? f.NumericLimit : null;
    }

    private static BillingException ChangeInProgress(CheckoutSessionRow open) =>
        new(409, BillingErrorCodes.ChangeInProgress, "A plan change is already in progress.",
            new Dictionary<string, string[]> { ["sessionId"] = new[] { open.Id.ToString() } });

    private async Task<CheckoutSessionResponse> ToResponseAsync(CheckoutSessionRow row, SubscriptionSummary? subscription, BillingActor actor, CancellationToken ct)
    {
        CheckoutPayload? checkout = null;
        if (Subs is { } subs && row.Status == CheckoutSessionStatus.Open.ToString()
            && string.Equals(row.Provider, _provider.Name, StringComparison.OrdinalIgnoreCase)
            && TryParsePlan(row.PlanCode, out var planCode))
        {
            var planRow = await _plans.GetByCodeAsync((int)planCode, ct).ConfigureAwait(false);
            if (planRow is not null)
            {
                // Only the public key id, the order id and the server-side amount go to the browser.
                var plan = char.ToUpperInvariant(row.PlanCode[0]) + row.PlanCode[1..].ToLowerInvariant();
                checkout = new CheckoutPayload(subs.PublicKeyId, row.ProviderSessionId, (long)Math.Round(planRow.MonthlyPrice * 100m, MidpointRounding.AwayFromZero),
                    planRow.Currency.ToUpperInvariant(), subs.CheckoutName, $"{plan} plan — monthly",
                    new CheckoutPrefill(null, actor.Email), new Dictionary<string, string> { ["sessionId"] = row.Id.ToString() });
            }
        }
        return new CheckoutSessionResponse(row.Id, row.ProviderSessionId, row.CheckoutUrl, row.ExpiresAt, row.Status, subscription, row.Provider, checkout);
    }
}
