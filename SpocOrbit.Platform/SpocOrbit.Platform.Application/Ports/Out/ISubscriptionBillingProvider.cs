using SpocOrbit.Platform.Application.Models.Billing;

namespace SpocOrbit.Platform.Application.Ports.Out;

/// <summary>
/// BE-BILL-002: a provider that charges through an in-page Checkout (Razorpay Orders) instead of a hosted redirect URL.
/// The amount is always the server's plan price; the session's <c>ProviderSessionId</c> is the provider order id.
/// Kept separate from <see cref="IBillingProvider"/> so the Stripe provider is untouched.
/// </summary>
public interface ISubscriptionBillingProvider : IBillingProvider
{
    /// <summary>Public key id for the browser Checkout (not a secret).</summary>
    string PublicKeyId { get; }

    /// <summary>Merchant name shown in Checkout.</summary>
    string CheckoutName { get; }

    /// <summary>True when the Checkout success signature matches (constant-time). Never throws on a bad signature.</summary>
    bool VerifyPayment(string paymentId, string orderId, string signature);

    /// <summary>Verifies the signature over the raw body and returns the normalized event; the event id comes from a header, not the body.</summary>
    BillingProviderEvent VerifyWebhook(string payload, string? signatureHeader, string? eventId);
}
