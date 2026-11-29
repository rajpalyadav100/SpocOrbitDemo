namespace SpocOrbit.Platform.Domain.Enum;

/// <summary>BE-FIX-BILL-001: lifecycle of a provider-hosted checkout session (persisted as its name).</summary>
public enum CheckoutSessionStatus
{
    Open = 0,
    Completed = 1,
    Expired = 2,
    Cancelled = 3,
    Failed = 4,

    /// <summary>BE-BILL-002: the browser signature was verified; the plan changes only once the provider confirms the subscription.</summary>
    PaymentVerified = 5
}
