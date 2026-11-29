namespace SpocOrbit.Platform.Domain.Constants;

/// <summary>BE-FIX-BILL-001: stable error codes for plan upgrade / checkout failures. Carried in the envelope's <c>Errors["code"]</c>.</summary>
public static class BillingErrorCodes
{
    public const string OwnerRequired = "BILLING.OWNER_REQUIRED";
    public const string AlreadyOnPlan = "BILLING.ALREADY_ON_PLAN";
    public const string NotAnUpgrade = "BILLING.NOT_AN_UPGRADE";
    public const string ChangeInProgress = "BILLING.CHANGE_IN_PROGRESS";
    public const string PlanNotFound = "BILLING.PLAN_NOT_FOUND";
    public const string PlanNotPurchasable = "BILLING.PLAN_NOT_PURCHASABLE";
    public const string ProviderNotConfigured = "BILLING.PROVIDER_NOT_CONFIGURED";
    public const string ProviderUnavailable = "BILLING.PROVIDER_UNAVAILABLE";
    public const string InvalidSignature = "BILLING.INVALID_SIGNATURE";
    public const string IdempotencyKeyRequired = "BILLING.IDEMPOTENCY_KEY_REQUIRED";
    public const string IdempotencyKeyReused = "BILLING.IDEMPOTENCY_KEY_REUSED";

    // BE-BILL-002 (Razorpay)
    public const string PaymentSignatureInvalid = "BILLING.PAYMENT_SIGNATURE_INVALID";
    public const string ProviderError = "BILLING.PROVIDER_ERROR";

    // BILL-XXX (subscription cancellation)
    public const string NotCancellable = "BILLING.NOT_CANCELLABLE";
    public const string CancelAlreadyScheduled = "BILLING.CANCEL_ALREADY_SCHEDULED";
    public const string CancelNotScheduled = "BILLING.CANCEL_NOT_SCHEDULED";
    public const string SubscriptionEnded = "BILLING.SUBSCRIPTION_ENDED";
}
