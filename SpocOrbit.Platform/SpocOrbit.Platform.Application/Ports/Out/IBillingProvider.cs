using SpocOrbit.Platform.Application.Models.Billing;

namespace SpocOrbit.Platform.Application.Ports.Out;

/// <summary>
/// BE-FIX-BILL-001: the payment provider (hosted checkout). Implementations throw <c>BillingException</c>
/// (PROVIDER_UNAVAILABLE / PROVIDER_NOT_CONFIGURED / INVALID_SIGNATURE) instead of returning null or a bare 500.
/// No card data ever passes through this port.
/// </summary>
public interface IBillingProvider
{
    /// <summary>Provider name used in the webhook route.</summary>
    string Name { get; }

    /// <summary>True when the provider secret key is present.</summary>
    bool IsConfigured { get; }

    Task<ProviderCheckoutSession> CreateCheckoutSessionAsync(ProviderCheckoutRequest request, CancellationToken ct = default);

    Task<ProviderCheckoutSession> GetCheckoutSessionAsync(string providerSessionId, CancellationToken ct = default);

    /// <summary>The amount/currency the provider will actually charge for a price (cached about 1 hour).</summary>
    Task<ProviderPrice> GetPriceAsync(string priceId, CancellationToken ct = default);

    /// <summary>Verifies the signature over the raw payload and returns the normalized event; throws on an invalid signature.</summary>
    BillingProviderEvent VerifyWebhook(string payload, string? signatureHeader);
}
