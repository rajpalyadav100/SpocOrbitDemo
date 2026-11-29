using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Models.Billing;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Domain.Constants;
using SpocOrbit.Platform.Domain.Exceptions;

namespace SpocOrbit.Platform.Infrastructure.ExternalServices.Billing;

/// <summary>BUG-BILL-001: local-development stand-in for the payment provider, so the upgrade flow can be exercised
/// without provider keys. "Checkout" redirects straight back to the success URL and every session reports as paid, so
/// the session-status lookup applies the upgrade. Selected only when <c>Billing:Provider</c> is <c>fake</c>, and
/// registration refuses to build it outside the Development environment. It holds no state and has no webhook.</summary>
public sealed class FakeBillingProvider : IBillingProvider
{
    private const string SessionPrefix = "cs_fake_";

    // Display prices for the placeholder price IDs in appsettings.Development.json.
    private static readonly Dictionary<string, decimal> Prices = new(StringComparer.OrdinalIgnoreCase)
    {
        ["price_test_starter"] = 19m,
        ["price_test_pro"] = 49m,
        ["price_test_agency"] = 149m
    };

    private readonly BillingOptions _options;

    public FakeBillingProvider(BillingOptions options) => _options = options;

    public string Name => _options.Provider;

    public bool IsConfigured => true;

    public Task<ProviderCheckoutSession> CreateCheckoutSessionAsync(ProviderCheckoutRequest request, CancellationToken ct = default) =>
        Task.FromResult(new ProviderCheckoutSession($"{SessionPrefix}{request.SessionId:N}", request.SuccessUrl,
            ProviderSessionState.Open, request.ExpiresAt, false, null, null));

    public Task<ProviderCheckoutSession> GetCheckoutSessionAsync(string providerSessionId, CancellationToken ct = default) =>
        Task.FromResult(new ProviderCheckoutSession(providerSessionId, null, ProviderSessionState.Complete,
            DateTimeOffset.UtcNow.AddMinutes(30), true, "cus_fake", "sub_fake"));

    public Task<ProviderPrice> GetPriceAsync(string priceId, CancellationToken ct = default) =>
        Prices.TryGetValue(priceId, out var amount)
            ? Task.FromResult(new ProviderPrice(amount, "USD", "Month"))
            : throw new BillingException(503, BillingErrorCodes.ProviderUnavailable, "Unknown price in the fake billing provider.");

    public BillingProviderEvent VerifyWebhook(string payload, string? signatureHeader) =>
        throw new BillingException(400, BillingErrorCodes.InvalidSignature, "The fake billing provider has no webhook.");
}
