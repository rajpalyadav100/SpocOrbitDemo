using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Models.Billing;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Application.Services;
using SpocOrbit.Platform.Domain.Abstractions;
using SpocOrbit.Platform.Domain.Constants;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Domain.Exceptions;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace SpocOrbit.Platform.Tests.Application;

/// <summary>
/// BE-FIX-BILL-001: upgrade checkout and webhook behaviour using in-memory fakes (no database, no network).
/// </summary>
public sealed class BillingServiceTests
{
    private static readonly Guid Org = Guid.NewGuid();
    private static readonly Guid User = Guid.NewGuid();
    private static readonly Guid FreeId = Guid.NewGuid();
    private static readonly Guid StarterId = Guid.NewGuid();
    private static readonly Guid ProId = Guid.NewGuid();
    private static readonly Guid AgencyId = Guid.NewGuid();

    private static BillingActor Owner => new(Org, User, true);

    private sealed class Rig
    {
        public FakePlanRepo Plans = new();
        public FakeBillingRepo Billing = new();
        public FakeProvider Provider = new();
        public FakeRazorpay Rz = new();
        public FixedClock Clock = new();
        public FakeUsage Usage = new();
        public BillingService Svc = null!;
    }

    private static Rig Build(bool providerConfigured = true, Action<BillingOptions>? configure = null)
    {
        var rig = new Rig();
        rig.Plans.Add(FreeId, PlanCode.Free, 0m);
        rig.Plans.Add(StarterId, PlanCode.Starter, 19m);
        rig.Plans.Add(ProId, PlanCode.Pro, 49m);
        rig.Plans.Add(AgencyId, PlanCode.Agency, 149m);
        rig.Plans.Features.Add(new PlanFeatureRow { PlanId = FreeId, FeatureCode = FeatureCodes.MaxWebsites, NumericLimit = 1, IsEnabled = true });
        rig.Plans.Features.Add(new PlanFeatureRow { PlanId = ProId, FeatureCode = FeatureCodes.MaxWebsites, NumericLimit = 25, IsEnabled = true });
        rig.Provider.IsConfigured = providerConfigured;
        rig.Billing.Plans = rig.Plans;

        var options = new BillingOptions { ReturnBaseUrl = "https://app.test" };
        options.Plans["STARTER"] = new BillingPlanOptions { ProviderPriceIdMonthly = "price_starter" };
        options.Plans["pro"] = new BillingPlanOptions { ProviderPriceIdMonthly = "price_pro" }; // lower-case key: the lookup is case-insensitive
        // AGENCY deliberately has no provider price.
        configure?.Invoke(options);

        rig.Svc = new BillingService(rig.Billing, rig.Plans, rig.Provider, rig.Usage, rig.Clock, options, NullLogger<BillingService>.Instance);
        return rig;
    }

    /// <summary>BE-BILL-002: the same catalog with Razorpay (Orders) as the active provider; the price is the plans-table price.</summary>
    private static Rig BuildRazorpay()
    {
        var rig = new Rig();
        rig.Plans.Add(FreeId, PlanCode.Free, 0m);
        rig.Plans.Add(StarterId, PlanCode.Starter, 19m);
        rig.Plans.Add(ProId, PlanCode.Pro, 49m);
        rig.Plans.Add(AgencyId, PlanCode.Agency, 149m);
        rig.Plans.Features.Add(new PlanFeatureRow { PlanId = FreeId, FeatureCode = FeatureCodes.MaxWebsites, NumericLimit = 1, IsEnabled = true });
        rig.Plans.Features.Add(new PlanFeatureRow { PlanId = ProId, FeatureCode = FeatureCodes.MaxWebsites, NumericLimit = 25, IsEnabled = true });
        rig.Billing.Plans = rig.Plans;

        rig.Svc = new BillingService(rig.Billing, rig.Plans, rig.Rz, rig.Usage, rig.Clock, new BillingOptions(), NullLogger<BillingService>.Instance);
        return rig;
    }

    private static BillingActor RzOwner => new(Org, User, true, "owner@example.com");

    private static async Task<CheckoutSessionResponse> StartRazorpayPro(Rig rig) =>
        await rig.Svc.CreateCheckoutSessionAsync(RzOwner, Input("PRO"));

    private static VerifyPaymentInput GoodPayment(CheckoutSessionResponse session) =>
        new("pay_1", session.ProviderSessionId, FakeRazorpay.ValidSignature);

    private static BillingProviderEvent RzOrderPaid(string orderId, Guid? notesOrganizationId = null, string eventId = "evt_rz_1") =>
        new(eventId, "order.paid", BillingEventKind.SubscriptionActive, orderId, null, null, true, null, notesOrganizationId);

    private static async Task<BillingException> Thrown(Func<Task> act) =>
        (await act.Should().ThrowAsync<BillingException>()).Which;

    private static CheckoutSessionInput Input(string plan, string key = "key-1") => new(plan, "Month", key);

    private static async Task<CheckoutSessionResponse> StartPro(Rig rig) =>
        await rig.Svc.CreateCheckoutSessionAsync(Owner, Input("PRO"));

    private static BillingProviderEvent Completed(string providerSessionId, string eventId = "evt_1") =>
        new(eventId, "checkout.session.completed", BillingEventKind.CheckoutCompleted, providerSessionId, "cus_1", "sub_1", true, null);

    // ---- permissions and validation ----

    [Fact]
    public async Task CreateCheckoutSession_NonOwner_Throws403OwnerRequired()
    {
        var rig = Build();
        var ex = await Thrown(() => rig.Svc.CreateCheckoutSessionAsync(new BillingActor(Org, User, false), Input("PRO")));
        ex.StatusCode.Should().Be(403);
        ex.Code.Should().Be(BillingErrorCodes.OwnerRequired);
    }

    [Fact]
    public async Task CreateCheckoutSession_CurrentPlan_Throws409AlreadyOnPlan()
    {
        var rig = Build();
        rig.Plans.Subscriptions[Org] = new SubscriptionRow { Id = Guid.NewGuid(), OrganizationId = Org, PlanId = ProId, Status = (int)SubscriptionStatus.Active };
        var ex = await Thrown(() => rig.Svc.CreateCheckoutSessionAsync(Owner, Input("PRO")));
        ex.Code.Should().Be(BillingErrorCodes.AlreadyOnPlan);
    }

    [Fact]
    public async Task CreateCheckoutSession_LowerPlan_Throws409NotAnUpgrade()
    {
        var rig = Build();
        rig.Plans.Subscriptions[Org] = new SubscriptionRow { Id = Guid.NewGuid(), OrganizationId = Org, PlanId = ProId, Status = (int)SubscriptionStatus.Active };
        var ex = await Thrown(() => rig.Svc.CreateCheckoutSessionAsync(Owner, Input("STARTER")));
        ex.Code.Should().Be(BillingErrorCodes.NotAnUpgrade);
    }

    [Fact]
    public async Task CreateCheckoutSession_PlanWithoutPrice_Throws422NotPurchasable()
    {
        var rig = Build();
        var ex = await Thrown(() => rig.Svc.CreateCheckoutSessionAsync(Owner, Input("AGENCY")));
        ex.StatusCode.Should().Be(422);
        ex.Code.Should().Be(BillingErrorCodes.PlanNotPurchasable);
    }

    [Fact]
    public async Task CreateCheckoutSession_ProviderNotConfigured_Throws503()
    {
        var rig = Build(providerConfigured: false);
        var ex = await Thrown(() => rig.Svc.CreateCheckoutSessionAsync(Owner, Input("PRO")));
        ex.StatusCode.Should().Be(503);
        ex.Code.Should().Be(BillingErrorCodes.ProviderNotConfigured);
    }

    [Fact]
    public async Task PreviewUpgrade_EmptyMonthlyPriceId_Throws422WithGenericMessage()
    {
        var rig = Build(configure: o => o.Plans["PRO"] = new BillingPlanOptions { ProviderPriceIdMonthly = " " });
        var ex = await Thrown(() => rig.Svc.PreviewUpgradeAsync(Owner, "PRO", "Month"));
        ex.StatusCode.Should().Be(422);
        ex.Code.Should().Be(BillingErrorCodes.PlanNotPurchasable);
        ex.Message.Should().NotContain("STARTER", "configured plan keys belong in the server log only");
    }

    [Fact]
    public async Task PreviewUpgrade_WithoutReturnBaseUrl_StillReturnsPreview()
    {
        var rig = Build(configure: o => o.ReturnBaseUrl = string.Empty);
        var preview = await rig.Svc.PreviewUpgradeAsync(Owner, "PRO", "Month");
        preview.TargetPlan.Should().Be("PRO");
        preview.Amount.Should().Be(49m);
    }

    // ---- checkout creation, idempotency, server-side values ----

    [Fact]
    public async Task CreateCheckoutSession_Owner_UsesServerPriceAndReturnUrls()
    {
        var rig = Build();
        var session = await StartPro(rig);

        session.Status.Should().Be("Open");
        session.CheckoutUrl.Should().NotBeNullOrEmpty();
        rig.Provider.LastRequest!.PriceId.Should().Be("price_pro");
        rig.Provider.LastRequest.SuccessUrl.Should().StartWith("https://app.test/settings/billing?checkout=success");
        rig.Provider.LastRequest.CancelUrl.Should().StartWith("https://app.test/settings/billing?checkout=cancelled");
        rig.Plans.Subscriptions.Should().BeEmpty("a created session must not change the plan");
    }

    [Fact]
    public async Task CreateCheckoutSession_SameKey_ReturnsSameSession()
    {
        var rig = Build();
        var first = await StartPro(rig);
        var second = await StartPro(rig);

        second.SessionId.Should().Be(first.SessionId);
        rig.Provider.CreateCalls.Should().Be(1);
    }

    [Fact]
    public async Task CreateCheckoutSession_OpenSessionForSamePlan_IsReusedWithNewKey()
    {
        var rig = Build();
        var first = await StartPro(rig);
        var second = await rig.Svc.CreateCheckoutSessionAsync(Owner, Input("PRO", "key-2"));

        second.SessionId.Should().Be(first.SessionId);
        rig.Provider.CreateCalls.Should().Be(1);
    }

    // ---- webhook ----

    [Fact]
    public async Task Webhook_InvalidSignature_Throws400AndChangesNothing()
    {
        var rig = Build();
        await StartPro(rig);
        rig.Provider.InvalidSignature = true;

        var ex = await Thrown(() => rig.Svc.ProcessWebhookAsync("stripe", "{}", "bad"));
        ex.StatusCode.Should().Be(400);
        ex.Code.Should().Be(BillingErrorCodes.InvalidSignature);
        rig.Plans.Subscriptions.Should().BeEmpty();
    }

    [Fact]
    public async Task Webhook_CheckoutCompleted_ActivatesPlanAndRaisesLimits()
    {
        var rig = Build();
        var session = await StartPro(rig);
        rig.Provider.NextEvent = Completed(session.ProviderSessionId);

        var result = await rig.Svc.ProcessWebhookAsync("stripe", "{}", "sig");

        result.Outcome.Should().Be("Applied");
        var sub = rig.Plans.Subscriptions[Org];
        sub.PlanId.Should().Be(ProId);
        sub.Status.Should().Be((int)SubscriptionStatus.Active);
        rig.Billing.Sessions[session.SessionId].Status.Should().Be("Completed");
        (await new PlanService(rig.Plans, rig.Clock, new BillingOptions()).GetFeatureLimitAsync(Org, FeatureCodes.MaxWebsites)).Should().Be(25);
    }

    [Fact]
    public async Task Webhook_DuplicateEvent_DoesNotApplyTwice()
    {
        var rig = Build();
        var session = await StartPro(rig);
        rig.Provider.NextEvent = Completed(session.ProviderSessionId);

        await rig.Svc.ProcessWebhookAsync("stripe", "{}", "sig");
        var second = await rig.Svc.ProcessWebhookAsync("stripe", "{}", "sig");

        second.Outcome.Should().Be("Duplicate");
        rig.Billing.ApplyCalls.Should().Be(1);
        rig.Usage.Events.Count(e => e == "billing.plan_changed").Should().Be(1);
    }

    [Fact]
    public async Task Webhook_PaymentFailed_MarksPastDueAndKeepsPlan()
    {
        var rig = Build();
        rig.Plans.Subscriptions[Org] = new SubscriptionRow { Id = Guid.NewGuid(), OrganizationId = Org, PlanId = ProId, Status = (int)SubscriptionStatus.Active };
        rig.Billing.CustomerOrg["cus_1"] = Org;
        rig.Provider.NextEvent = new BillingProviderEvent("evt_2", "invoice.payment_failed", BillingEventKind.PaymentFailed, null, "cus_1", "sub_1", false, null);

        await rig.Svc.ProcessWebhookAsync("stripe", "{}", "sig");

        rig.Plans.Subscriptions[Org].PlanId.Should().Be(ProId);
        rig.Plans.Subscriptions[Org].Status.Should().Be((int)SubscriptionStatus.PastDue);
    }

    // ---- session status: redirect alone never upgrades ----

    [Fact]
    public async Task GetCheckoutSession_ProviderStillOpen_LeavesPlanUnchanged()
    {
        var rig = Build();
        var session = await StartPro(rig);
        rig.Provider.Remote = new ProviderCheckoutSession(session.ProviderSessionId, "https://pay.test/x", ProviderSessionState.Open, DateTimeOffset.UtcNow.AddMinutes(20), false, null, null);

        var status = await rig.Svc.GetCheckoutSessionAsync(Owner, session.SessionId);

        status.Status.Should().Be("Open");
        rig.Plans.Subscriptions.Should().BeEmpty();
    }

    [Fact]
    public async Task GetCheckoutSession_ProviderCompleteBeforeWebhook_AppliesUpgrade()
    {
        var rig = Build();
        var session = await StartPro(rig);
        rig.Provider.Remote = new ProviderCheckoutSession(session.ProviderSessionId, null, ProviderSessionState.Complete, DateTimeOffset.UtcNow.AddMinutes(20), true, "cus_1", "sub_1");

        var status = await rig.Svc.GetCheckoutSessionAsync(Owner, session.SessionId);

        status.Status.Should().Be("Completed");
        status.Subscription!.Plan.Should().Be("PRO");
        rig.Plans.Subscriptions[Org].PlanId.Should().Be(ProId);
    }

    [Fact]
    public async Task GetCheckoutSession_OtherOrganization_ThrowsNotFound()
    {
        var rig = Build();
        var session = await StartPro(rig);

        var act = () => rig.Svc.GetCheckoutSessionAsync(new BillingActor(Guid.NewGuid(), Guid.NewGuid(), true), session.SessionId);
        await act.Should().ThrowAsync<NotFoundException>();
    }

    // ---- BE-BILL-002: Razorpay ----

    [Fact]
    public async Task PreviewUpgrade_Razorpay_ShowsPlansTablePrice()
    {
        var rig = BuildRazorpay();
        var preview = await rig.Svc.PreviewUpgradeAsync(RzOwner, "PRO", "Month");

        preview.Amount.Should().Be(49m);
        preview.Currency.Should().Be("USD");
        preview.Provider.Should().Be("razorpay");
        preview.ChangeType.Should().Be("NewSubscription");
    }

    [Fact]
    public async Task CreateCheckoutSession_Razorpay_ChargesServerPriceAndReturnsCheckoutPayload()
    {
        var rig = BuildRazorpay();
        var session = await StartRazorpayPro(rig);

        rig.Rz.LastRequest!.Amount.Should().Be(49m, "the amount is the plans-table price, never a client value");
        rig.Rz.LastRequest.Currency.Should().Be("USD");
        rig.Rz.LastRequest.CustomerEmail.Should().Be("owner@example.com");
        session.Status.Should().Be("Open");
        session.Checkout!.KeyId.Should().Be("rzp_test_key");
        session.Checkout.OrderId.Should().Be(session.ProviderSessionId);
        session.Checkout.Amount.Should().Be(4900);
        session.Checkout.Currency.Should().Be("USD");
        session.Checkout.Notes["sessionId"].Should().Be(session.SessionId.ToString());
        rig.Plans.Subscriptions.Should().BeEmpty("a created order must not change the plan");
    }

    [Fact]
    public async Task CreateCheckoutSession_RazorpayPaidToHigherPlan_IsAllowed()
    {
        var rig = BuildRazorpay();
        rig.Plans.Subscriptions[Org] = new SubscriptionRow { Id = Guid.NewGuid(), OrganizationId = Org, PlanId = StarterId, Status = (int)SubscriptionStatus.Active };

        var session = await StartRazorpayPro(rig);

        session.Status.Should().Be("Open");
        rig.Rz.LastRequest!.Amount.Should().Be(49m);
    }

    [Fact]
    public async Task VerifyCheckoutPayment_ValidSignature_MarksVerifiedButDoesNotUpgrade()
    {
        var rig = BuildRazorpay();
        var session = await StartRazorpayPro(rig);

        var result = await rig.Svc.VerifyCheckoutPaymentAsync(RzOwner, session.SessionId, GoodPayment(session));

        result.Status.Should().Be("PaymentVerified");
        result.SubscriptionStatus.Should().Be("Pending");
        rig.Plans.Subscriptions.Should().BeEmpty("only a provider confirmation changes the plan");
    }

    [Fact]
    public async Task VerifyCheckoutPayment_WrongSignature_Throws400AuditsAndLeavesSessionOpen()
    {
        var rig = BuildRazorpay();
        var session = await StartRazorpayPro(rig);

        var ex = await Thrown(() => rig.Svc.VerifyCheckoutPaymentAsync(RzOwner, session.SessionId, GoodPayment(session) with { Signature = "tampered" }));

        ex.StatusCode.Should().Be(400);
        ex.Code.Should().Be(BillingErrorCodes.PaymentSignatureInvalid);
        rig.Billing.Sessions[session.SessionId].Status.Should().Be("Open");
        rig.Usage.Events.Should().Contain("billing.payment_signature_invalid");
    }

    [Fact]
    public async Task VerifyCheckoutPayment_OrderIdOfAnotherSession_Throws400()
    {
        var rig = BuildRazorpay();
        var session = await StartRazorpayPro(rig);

        var ex = await Thrown(() => rig.Svc.VerifyCheckoutPaymentAsync(RzOwner, session.SessionId, GoodPayment(session) with { OrderId = "order_other" }));

        ex.Code.Should().Be(BillingErrorCodes.PaymentSignatureInvalid);
        rig.Billing.Sessions[session.SessionId].Status.Should().Be("Open");
    }

    [Fact]
    public async Task VerifyCheckoutPayment_OtherOrganization_ThrowsNotFound()
    {
        var rig = BuildRazorpay();
        var session = await StartRazorpayPro(rig);

        var act = () => rig.Svc.VerifyCheckoutPaymentAsync(new BillingActor(Guid.NewGuid(), Guid.NewGuid(), true), session.SessionId, GoodPayment(session));
        await act.Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task Webhook_RazorpayOrderPaid_ActivatesPlanAndRaisesLimits()
    {
        var rig = BuildRazorpay();
        var session = await StartRazorpayPro(rig);
        rig.Rz.NextEvent = RzOrderPaid(session.ProviderSessionId, Org);

        var result = await rig.Svc.ProcessWebhookAsync("razorpay", "{}", "sig", "evt_rz_1");

        result.Outcome.Should().Be("Applied");
        rig.Plans.Subscriptions[Org].PlanId.Should().Be(ProId);
        rig.Plans.Subscriptions[Org].Status.Should().Be((int)SubscriptionStatus.Active);
        rig.Billing.Sessions[session.SessionId].Status.Should().Be("Completed");
        (await new PlanService(rig.Plans, rig.Clock, new BillingOptions()).GetFeatureLimitAsync(Org, FeatureCodes.MaxWebsites)).Should().Be(25);
    }

    [Fact]
    public async Task Webhook_RazorpayOrganizationMismatchInNotes_ChangesNothing()
    {
        var rig = BuildRazorpay();
        var session = await StartRazorpayPro(rig);
        rig.Rz.NextEvent = RzOrderPaid(session.ProviderSessionId, Guid.NewGuid());

        var result = await rig.Svc.ProcessWebhookAsync("razorpay", "{}", "sig", "evt_rz_1");

        result.Outcome.Should().Be("OrgMismatch");
        rig.Plans.Subscriptions.Should().BeEmpty();
        rig.Billing.Sessions[session.SessionId].Status.Should().Be("Open");
    }

    [Fact]
    public async Task Webhook_RazorpayPaymentFailed_MarksSessionFailedAndKeepsPlan()
    {
        var rig = BuildRazorpay();
        var session = await StartRazorpayPro(rig);
        rig.Rz.NextEvent = new BillingProviderEvent("evt_rz_2", "payment.failed", BillingEventKind.SessionPaymentFailed,
            session.ProviderSessionId, null, null, false, null, Org);

        await rig.Svc.ProcessWebhookAsync("razorpay", "{}", "sig", "evt_rz_2");

        rig.Billing.Sessions[session.SessionId].Status.Should().Be("Failed");
        rig.Plans.Subscriptions.Should().BeEmpty();
    }

    [Fact]
    public async Task Webhook_StripeRouteWhileRazorpayActive_ThrowsNotFound()
    {
        var rig = BuildRazorpay();
        var act = () => rig.Svc.ProcessWebhookAsync("stripe", "{}", "sig");
        await act.Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task GetCheckoutSession_RazorpayVerifiedWithinGrace_DoesNotAskProviderOrUpgrade()
    {
        var rig = BuildRazorpay();
        var session = await StartRazorpayPro(rig);
        await rig.Svc.VerifyCheckoutPaymentAsync(RzOwner, session.SessionId, GoodPayment(session));
        rig.Rz.Remote = new ProviderCheckoutSession(session.ProviderSessionId, null, ProviderSessionState.Complete, rig.Clock.UtcNow, true, null, null);

        var status = await rig.Svc.GetCheckoutSessionAsync(RzOwner, session.SessionId);

        status.Status.Should().Be("PaymentVerified");
        rig.Rz.GetCalls.Should().Be(0);
        rig.Plans.Subscriptions.Should().BeEmpty();
    }

    [Fact]
    public async Task GetCheckoutSession_RazorpayVerifiedAndWebhookMissing_ActivatesFromProviderStatus()
    {
        var rig = BuildRazorpay();
        var session = await StartRazorpayPro(rig);
        await rig.Svc.VerifyCheckoutPaymentAsync(RzOwner, session.SessionId, GoodPayment(session));
        rig.Clock.UtcNow = rig.Clock.UtcNow.AddSeconds(31);
        rig.Rz.Remote = new ProviderCheckoutSession(session.ProviderSessionId, null, ProviderSessionState.Complete, rig.Clock.UtcNow, true, null, null);

        var status = await rig.Svc.GetCheckoutSessionAsync(RzOwner, session.SessionId);

        status.Status.Should().Be("Completed");
        status.Subscription!.Plan.Should().Be("PRO");
        rig.Plans.Subscriptions[Org].PlanId.Should().Be(ProId);
    }

    // ---- BILL-XXX: subscription cancellation, resume and expiry ----

    private static SubscriptionRow PaidSub(Rig rig, Guid org, bool cancelScheduled = false, int daysLeft = 20)
    {
        var sub = new SubscriptionRow
        {
            Id = Guid.NewGuid(), OrganizationId = org, PlanId = ProId, Status = (int)SubscriptionStatus.Active,
            CurrentPeriodEnd = rig.Clock.UtcNow.AddDays(daysLeft), CancelAtPeriodEnd = cancelScheduled
        };
        rig.Plans.Subscriptions[org] = sub;
        return sub;
    }

    [Fact]
    public async Task CancelSubscription_Owner_SchedulesAtPeriodEnd_AndAudits()
    {
        var rig = BuildRazorpay();
        var sub = PaidSub(rig, Org);

        var result = await rig.Svc.CancelSubscriptionAsync(Owner);

        result.Status.Should().Be("cancellation_scheduled");
        result.CancelAt.Should().Be(sub.CurrentPeriodEnd);
        result.AccessUntil.Should().Be(sub.CurrentPeriodEnd);
        sub.CancelAtPeriodEnd.Should().BeTrue();
        sub.PlanId.Should().Be(ProId, "paid access is kept until the period ends");
        rig.Usage.Events.Should().Contain("billing.cancel_scheduled");
    }

    [Fact]
    public async Task CancelSubscription_NonOwner_Throws403OwnerRequired()
    {
        var rig = BuildRazorpay();
        var sub = PaidSub(rig, Org);

        var ex = await Thrown(() => rig.Svc.CancelSubscriptionAsync(new BillingActor(Org, User, false)));

        ex.StatusCode.Should().Be(403);
        ex.Code.Should().Be(BillingErrorCodes.OwnerRequired);
        sub.CancelAtPeriodEnd.Should().BeFalse();
    }

    [Fact]
    public async Task CancelSubscription_NoPaidPlan_Throws409NotCancellable()
    {
        var rig = BuildRazorpay();
        var ex = await Thrown(() => rig.Svc.CancelSubscriptionAsync(Owner));
        ex.StatusCode.Should().Be(409);
        ex.Code.Should().Be(BillingErrorCodes.NotCancellable);
    }

    [Fact]
    public async Task CancelSubscription_AlreadyScheduled_Throws409()
    {
        var rig = BuildRazorpay();
        PaidSub(rig, Org, cancelScheduled: true);
        var ex = await Thrown(() => rig.Svc.CancelSubscriptionAsync(Owner));
        ex.Code.Should().Be(BillingErrorCodes.CancelAlreadyScheduled);
        rig.Usage.Events.Should().NotContain("billing.cancel_scheduled");
    }

    [Fact]
    public async Task CancelSubscription_OtherOrganizationsSubscription_IsNotTouched()
    {
        var rig = BuildRazorpay();
        var other = PaidSub(rig, Guid.NewGuid());

        var ex = await Thrown(() => rig.Svc.CancelSubscriptionAsync(Owner));

        ex.Code.Should().Be(BillingErrorCodes.NotCancellable);
        other.CancelAtPeriodEnd.Should().BeFalse();
    }

    [Fact]
    public async Task ResumeSubscription_Scheduled_ClearsCancellation()
    {
        var rig = BuildRazorpay();
        var sub = PaidSub(rig, Org, cancelScheduled: true);

        var result = await rig.Svc.ResumeSubscriptionAsync(Owner);

        result.Status.Should().Be("active");
        result.CancelAt.Should().BeNull();
        sub.CancelAtPeriodEnd.Should().BeFalse();
        rig.Usage.Events.Should().Contain("billing.cancel_resumed");
    }

    [Fact]
    public async Task ResumeSubscription_AfterPeriodEnd_Throws409SubscriptionEnded()
    {
        var rig = BuildRazorpay();
        PaidSub(rig, Org, cancelScheduled: true, daysLeft: -1);
        var ex = await Thrown(() => rig.Svc.ResumeSubscriptionAsync(Owner));
        ex.Code.Should().Be(BillingErrorCodes.SubscriptionEnded);
    }

    [Fact]
    public async Task ExpireDue_CancelledAfterPeriodEnd_MovesToFreeOnce()
    {
        var rig = BuildRazorpay();
        var sub = PaidSub(rig, Org, cancelScheduled: true, daysLeft: -1);

        var first = await rig.Svc.ExpireDueSubscriptionsAsync(25);
        var second = await rig.Svc.ExpireDueSubscriptionsAsync(25);

        first.Should().Be(1);
        second.Should().Be(0, "a re-run changes nothing");
        sub.PlanId.Should().Be(FreeId);
        sub.CancelAtPeriodEnd.Should().BeFalse();
        rig.Usage.Events.Count(e => e == "billing.subscription_expired").Should().Be(1);
        rig.Usage.Events.Should().Contain("billing.plan_changed");
    }

    [Fact]
    public async Task ExpireDue_LapsedNotCancelled_UntouchedWhileLapsedExpiryIsOff()
    {
        var rig = BuildRazorpay();
        var sub = PaidSub(rig, Org, daysLeft: -10);

        var expired = await rig.Svc.ExpireDueSubscriptionsAsync(25);

        expired.Should().Be(0);
        sub.PlanId.Should().Be(ProId);
    }

    [Fact]
    public async Task Webhook_InvoicePaid_ForSubscriptionAlreadyOnFree_DoesNotRevive()
    {
        var rig = Build();
        rig.Plans.Subscriptions[Org] = new SubscriptionRow { Id = Guid.NewGuid(), OrganizationId = Org, PlanId = FreeId, Status = (int)SubscriptionStatus.Active, CurrentPeriodEnd = rig.Clock.UtcNow };
        rig.Billing.CustomerOrg["cus_1"] = Org;
        rig.Provider.NextEvent = new BillingProviderEvent("evt_late", "invoice.paid", BillingEventKind.InvoicePaid, null, "cus_1", "sub_1", true, rig.Clock.UtcNow.AddDays(30));

        var result = await rig.Svc.ProcessWebhookAsync("stripe", "{}", "sig");

        result.Outcome.Should().Be("Ignored");
        rig.Plans.Subscriptions[Org].PlanId.Should().Be(FreeId);
    }

    // ---- fakes ----

    private sealed class FixedClock : IClock
    {
        public DateTimeOffset UtcNow { get; set; } = new(2026, 11, 5, 10, 0, 0, TimeSpan.Zero);
    }

    /// <summary>BE-BILL-002: an in-page-checkout (Razorpay Orders) provider; only <see cref="ValidSignature"/> verifies.</summary>
    private sealed class FakeRazorpay : ISubscriptionBillingProvider
    {
        public const string ValidSignature = "valid-signature";

        public bool IsConfigured => true;
        public string Name => "razorpay";
        public string PublicKeyId => "rzp_test_key";
        public string CheckoutName => "SpocOrbit";
        public int CreateCalls;
        public int GetCalls;
        public ProviderCheckoutRequest? LastRequest;
        public ProviderCheckoutSession? Remote;
        public BillingProviderEvent? NextEvent;

        public Task<ProviderCheckoutSession> CreateCheckoutSessionAsync(ProviderCheckoutRequest request, CancellationToken ct = default)
        {
            CreateCalls++;
            LastRequest = request;
            return Task.FromResult(new ProviderCheckoutSession($"order_{CreateCalls}", null, ProviderSessionState.Open, request.ExpiresAt, false, null, null));
        }

        public Task<ProviderCheckoutSession> GetCheckoutSessionAsync(string providerSessionId, CancellationToken ct = default)
        {
            GetCalls++;
            return Task.FromResult(Remote!);
        }

        public Task<ProviderPrice> GetPriceAsync(string priceId, CancellationToken ct = default) => throw new InvalidOperationException("Razorpay charges the plans-table price.");
        public bool VerifyPayment(string paymentId, string orderId, string signature) => signature == ValidSignature;
        public BillingProviderEvent VerifyWebhook(string payload, string? signatureHeader) => throw new InvalidOperationException("event id required");
        public BillingProviderEvent VerifyWebhook(string payload, string? signatureHeader, string? eventId) => NextEvent!;
    }

    private sealed class FakeUsage : IUsageRepository
    {
        public readonly List<string> Events = new();
        public Task<long> GetUsedAsync(Guid organizationId, string featureCode, DateTimeOffset periodStart, CancellationToken ct = default) => Task.FromResult(0L);
        public Task IncrementAsync(Guid organizationId, string featureCode, DateTimeOffset periodStart, DateTimeOffset periodEnd, long delta, CancellationToken ct = default) => Task.CompletedTask;
        public Task AddEventAsync(Guid organizationId, string featureCode, long delta, Guid? actorUserId, string? note, CancellationToken ct = default)
        {
            Events.Add(featureCode);
            return Task.CompletedTask;
        }
    }

    private sealed class FakeProvider : IBillingProvider
    {
        public bool IsConfigured { get; set; } = true;
        public string Name => "stripe";
        public int CreateCalls;
        public ProviderCheckoutRequest? LastRequest;
        public ProviderCheckoutSession? Remote;
        public BillingProviderEvent? NextEvent;
        public bool InvalidSignature;

        public Task<ProviderCheckoutSession> CreateCheckoutSessionAsync(ProviderCheckoutRequest request, CancellationToken ct = default)
        {
            CreateCalls++;
            LastRequest = request;
            return Task.FromResult(new ProviderCheckoutSession($"cs_test_{CreateCalls}", "https://pay.test/session", ProviderSessionState.Open, request.ExpiresAt, false, null, null));
        }

        public Task<ProviderCheckoutSession> GetCheckoutSessionAsync(string providerSessionId, CancellationToken ct = default) => Task.FromResult(Remote!);
        public Task<ProviderPrice> GetPriceAsync(string priceId, CancellationToken ct = default) => Task.FromResult(new ProviderPrice(49m, "USD", "Month"));

        public BillingProviderEvent VerifyWebhook(string payload, string? signatureHeader) =>
            InvalidSignature
                ? throw new BillingException(400, BillingErrorCodes.InvalidSignature, "Invalid webhook signature.")
                : NextEvent!;
    }

    private sealed class FakeBillingRepo : IBillingRepository
    {
        public readonly Dictionary<Guid, CheckoutSessionRow> Sessions = new();
        public readonly Dictionary<string, bool> Events = new();
        public readonly Dictionary<string, Guid> CustomerOrg = new();
        public FakePlanRepo? Plans;
        public int ApplyCalls;

        public Task<CheckoutSessionRow?> GetSessionAsync(Guid organizationId, Guid sessionId, CancellationToken ct = default) =>
            Task.FromResult(Sessions.TryGetValue(sessionId, out var s) && s.OrganizationId == organizationId ? s : null);
        public Task<CheckoutSessionRow?> GetSessionByProviderIdAsync(string provider, string providerSessionId, CancellationToken ct = default) =>
            Task.FromResult(Sessions.Values.FirstOrDefault(s => s.Provider == provider && s.ProviderSessionId == providerSessionId));
        public Task<CheckoutSessionRow?> GetSessionByIdempotencyKeyAsync(Guid organizationId, Guid userId, string idempotencyKey, CancellationToken ct = default) =>
            Task.FromResult(Sessions.Values.FirstOrDefault(s => s.OrganizationId == organizationId && s.CreatedBy == userId && s.IdempotencyKey == idempotencyKey));
        public Task<CheckoutSessionRow?> GetOpenSessionAsync(Guid organizationId, DateTimeOffset now, CancellationToken ct = default) =>
            Task.FromResult(Sessions.Values.FirstOrDefault(s => s.OrganizationId == organizationId && s.Status is "Open" or "PaymentVerified" && s.ExpiresAt > now));
        public Task<bool> TryInsertSessionAsync(CheckoutSessionRow row, CancellationToken ct = default)
        {
            Sessions[row.Id] = row;
            return Task.FromResult(true);
        }
        public Task<bool> TryCancelOpenSessionAsync(Guid organizationId, Guid sessionId, CancellationToken ct = default)
        {
            if (!Sessions.TryGetValue(sessionId, out var s) || s.OrganizationId != organizationId || s.Status != "Open") return Task.FromResult(false);
            s.Status = "Cancelled";
            return Task.FromResult(true);
        }
        public Task SetSessionStatusAsync(Guid sessionId, string status, DateTimeOffset? completedAt, CancellationToken ct = default)
        {
            Sessions[sessionId].Status = status;
            return Task.CompletedTask;
        }
        public Task<bool> TryClaimEventAsync(string provider, string eventId, string eventType, DateTimeOffset now, CancellationToken ct = default)
        {
            if (!Events.TryGetValue(eventId, out var processed))
            {
                Events[eventId] = false;
                return Task.FromResult(true);
            }
            return Task.FromResult(!processed);
        }
        public Task CompleteEventAsync(string provider, string eventId, string outcome, DateTimeOffset now, CancellationToken ct = default)
        {
            Events[eventId] = true;
            return Task.CompletedTask;
        }
        public Task<string?> GetProviderCustomerIdAsync(Guid organizationId, CancellationToken ct = default) => Task.FromResult<string?>(null);
        public Task MarkSessionPaymentVerifiedAsync(Guid sessionId, string paymentId, DateTimeOffset now, CancellationToken ct = default)
        {
            var s = Sessions[sessionId];
            if (s.Status == "Open")
            {
                s.Status = "PaymentVerified";
                s.ProviderPaymentId = paymentId;
                s.VerifiedAt = now;
            }
            return Task.CompletedTask;
        }
        public Task<IReadOnlyList<CheckoutSessionRow>> ListSessionsAwaitingConfirmationAsync(string provider, DateTimeOffset createdAfter,
            DateTimeOffset createdBefore, int limit, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<CheckoutSessionRow>>(new List<CheckoutSessionRow>());
        public Task<Guid?> ApplyPlanAsync(Guid organizationId, Guid planId, int status, DateTimeOffset periodStart, DateTimeOffset periodEnd,
            string? customerId, string? subscriptionId, DateTimeOffset now, CancellationToken ct = default)
        {
            ApplyCalls++;
            Guid? previous = Plans!.Subscriptions.TryGetValue(organizationId, out var existing) ? existing.PlanId : null;
            Plans.Subscriptions[organizationId] = new SubscriptionRow { Id = existing?.Id ?? Guid.NewGuid(), OrganizationId = organizationId, PlanId = planId, Status = status, CurrentPeriodEnd = periodEnd };
            if (customerId is not null)
                CustomerOrg[customerId] = organizationId;
            return Task.FromResult(previous);
        }
        public Task<SubscriptionRow?> FindSubscriptionByProviderAsync(string? customerId, string? subscriptionId, CancellationToken ct = default) =>
            Task.FromResult(customerId is not null && CustomerOrg.TryGetValue(customerId, out var org) ? Plans!.Subscriptions[org] : null);
        public Task SetSubscriptionStatusAsync(Guid subscriptionId, int status, DateTimeOffset? periodEnd, DateTimeOffset now, CancellationToken ct = default)
        {
            Plans!.Subscriptions.Values.First(s => s.Id == subscriptionId).Status = status;
            return Task.CompletedTask;
        }

        // BILL-XXX: same guards as the SQL (tenant, live status, period not over).
        private static bool Live(SubscriptionRow s) => s.Status is 0 or 1 or 2;

        public Task<bool> TryScheduleCancellationAsync(Guid organizationId, Guid subscriptionId, Guid requestedBy, DateTimeOffset now, CancellationToken ct = default)
        {
            var s = Plans!.Subscriptions.Values.FirstOrDefault(x => x.Id == subscriptionId && x.OrganizationId == organizationId);
            if (s is null || s.CancelAtPeriodEnd || !Live(s) || s.CurrentPeriodEnd <= now) return Task.FromResult(false);
            s.CancelAtPeriodEnd = true;
            s.CancelRequestedAt = now;
            return Task.FromResult(true);
        }
        public Task<bool> TryClearCancellationAsync(Guid organizationId, Guid subscriptionId, DateTimeOffset now, CancellationToken ct = default)
        {
            var s = Plans!.Subscriptions.Values.FirstOrDefault(x => x.Id == subscriptionId && x.OrganizationId == organizationId);
            if (s is null || !s.CancelAtPeriodEnd || !Live(s) || s.CurrentPeriodEnd <= now) return Task.FromResult(false);
            s.CancelAtPeriodEnd = false;
            s.CancelRequestedAt = null;
            return Task.FromResult(true);
        }
        public Task<IReadOnlyList<SubscriptionRow>> ListSubscriptionsDueForExpiryAsync(DateTimeOffset now, DateTimeOffset? lapsedBefore, Guid freePlanId,
            int limit, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<SubscriptionRow>>(Plans!.Subscriptions.Values
                .Where(s => Live(s) && s.PlanId != freePlanId
                            && ((s.CancelAtPeriodEnd && s.CurrentPeriodEnd <= now) || (lapsedBefore is { } lb && s.CurrentPeriodEnd <= lb)))
                .Take(limit)
                .Select(s => new SubscriptionRow { Id = s.Id, OrganizationId = s.OrganizationId, PlanId = s.PlanId, Status = s.Status, CurrentPeriodEnd = s.CurrentPeriodEnd, CancelAtPeriodEnd = s.CancelAtPeriodEnd })
                .ToList());
        public Task<bool> TryExpireSubscriptionAsync(Guid subscriptionId, Guid expectedPlanId, DateTimeOffset expectedPeriodEnd, Guid freePlanId,
            DateTimeOffset now, CancellationToken ct = default)
        {
            var s = Plans!.Subscriptions.Values.FirstOrDefault(x => x.Id == subscriptionId);
            if (s is null || !Live(s) || s.PlanId != expectedPlanId || s.CurrentPeriodEnd != expectedPeriodEnd) return Task.FromResult(false);
            s.PlanId = freePlanId;
            s.Status = (int)SubscriptionStatus.Active;
            s.CurrentPeriodEnd = now;
            s.CancelAtPeriodEnd = false;
            return Task.FromResult(true);
        }
    }

    private sealed class FakePlanRepo : IPlanRepository
    {
        public readonly Dictionary<Guid, PlanRow> Plans = new();
        public readonly List<PlanFeatureRow> Features = new();
        public readonly Dictionary<Guid, SubscriptionRow> Subscriptions = new();

        public void Add(Guid id, PlanCode code, decimal price) =>
            Plans[id] = new PlanRow { Id = id, Code = (int)code, Name = code.ToString(), MonthlyPrice = price, Currency = "USD", IsActive = true };

        public Task<IReadOnlyList<PlanRow>> ListActivePlansAsync(CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<PlanRow>>(Plans.Values.OrderBy(p => p.Code).ToList());
        public Task<IReadOnlyList<PlanFeatureRow>> ListFeaturesAsync(IReadOnlyList<Guid> planIds, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<PlanFeatureRow>>(Features.Where(f => planIds.Contains(f.PlanId)).ToList());
        public Task<PlanRow?> GetByIdAsync(Guid planId, CancellationToken ct = default) => Task.FromResult(Plans.TryGetValue(planId, out var p) ? p : null);
        public Task<PlanRow?> GetByCodeAsync(int code, CancellationToken ct = default) => Task.FromResult(Plans.Values.FirstOrDefault(p => p.Code == code));
        public Task<IReadOnlyList<PlanFeatureRow>> GetFeaturesForPlanAsync(Guid planId, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<PlanFeatureRow>>(Features.Where(f => f.PlanId == planId).ToList());
        public Task<SubscriptionRow?> GetActiveSubscriptionAsync(Guid organizationId, CancellationToken ct = default) =>
            Task.FromResult(Subscriptions.TryGetValue(organizationId, out var s) ? s : null);
    }
}
