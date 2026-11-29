using System.Collections.Concurrent;
using System.Globalization;
using System.Net.Http.Headers;
using System.Text.Json;
using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Models.Billing;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Domain.Abstractions;
using SpocOrbit.Platform.Domain.Constants;
using SpocOrbit.Platform.Domain.Exceptions;
using Microsoft.Extensions.Logging;

namespace SpocOrbit.Platform.Infrastructure.ExternalServices.Billing;

/// <summary>BE-FIX-BILL-001: Stripe Checkout (hosted) over its REST API. Card data never reaches SpocOrbit.
/// Every failure surfaces as a coded <see cref="BillingException"/>; response bodies, keys and signatures are never logged.</summary>
public sealed class StripeBillingProvider : IBillingProvider
{
    private static readonly TimeSpan PriceCacheTtl = TimeSpan.FromHours(1);
    // The typed HttpClient is transient, so the price cache must be static to be shared.
    private static readonly ConcurrentDictionary<string, (ProviderPrice Price, DateTimeOffset At)> PriceCache = new();

    private readonly HttpClient _client;
    private readonly BillingOptions _options;
    private readonly IClock _clock;
    private readonly ILogger<StripeBillingProvider> _logger;

    public StripeBillingProvider(HttpClient client, BillingOptions options, IClock clock, ILogger<StripeBillingProvider> logger)
    {
        _client = client;
        _options = options;
        _clock = clock;
        _logger = logger;
    }

    public string Name => _options.Provider;

    public bool IsConfigured => !string.IsNullOrWhiteSpace(_options.SecretKey);

    public async Task<ProviderCheckoutSession> CreateCheckoutSessionAsync(ProviderCheckoutRequest request, CancellationToken ct = default)
    {
        var form = new List<KeyValuePair<string, string>>
        {
            new("mode", "subscription"),
            new("line_items[0][price]", request.PriceId),
            new("line_items[0][quantity]", "1"),
            new("success_url", request.SuccessUrl),
            new("cancel_url", request.CancelUrl),
            new("client_reference_id", request.SessionId.ToString()),
            new("metadata[organization_id]", request.OrganizationId.ToString()),
            new("metadata[plan_code]", request.PlanCode),
            // Stripe requires an expiry at least 30 minutes ahead.
            new("expires_at", request.ExpiresAt.AddMinutes(1).ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture))
        };
        if (!string.IsNullOrWhiteSpace(request.CustomerId))
            form.Add(new("customer", request.CustomerId));

        using var doc = await SendAsync(HttpMethod.Post, "checkout/sessions", new FormUrlEncodedContent(form), request.IdempotencyKey, ct).ConfigureAwait(false);
        return ParseSession(doc.RootElement);
    }

    public async Task<ProviderCheckoutSession> GetCheckoutSessionAsync(string providerSessionId, CancellationToken ct = default)
    {
        using var doc = await SendAsync(HttpMethod.Get, $"checkout/sessions/{Uri.EscapeDataString(providerSessionId)}", null, null, ct).ConfigureAwait(false);
        return ParseSession(doc.RootElement);
    }

    public async Task<ProviderPrice> GetPriceAsync(string priceId, CancellationToken ct = default)
    {
        var now = _clock.UtcNow;
        if (PriceCache.TryGetValue(priceId, out var cached) && now - cached.At < PriceCacheTtl)
            return cached.Price;

        using var doc = await SendAsync(HttpMethod.Get, $"prices/{Uri.EscapeDataString(priceId)}", null, null, ct).ConfigureAwait(false);
        var root = doc.RootElement;
        if (!root.TryGetProperty("unit_amount", out var amount) || amount.ValueKind != JsonValueKind.Number)
            throw new BillingException(503, BillingErrorCodes.ProviderUnavailable, "The payment provider returned an unexpected response.");

        var interval = root.TryGetProperty("recurring", out var recurring) && recurring.ValueKind == JsonValueKind.Object
            ? GetString(recurring, "interval") ?? "month"
            : "month";
        var price = new ProviderPrice(amount.GetInt64() / 100m, (GetString(root, "currency") ?? "usd").ToUpperInvariant(),
            string.Equals(interval, "year", StringComparison.OrdinalIgnoreCase) ? "Year" : "Month");
        PriceCache[priceId] = (price, now);
        return price;
    }

    public BillingProviderEvent VerifyWebhook(string payload, string? signatureHeader)
    {
        if (string.IsNullOrWhiteSpace(_options.WebhookSecret))
            throw new BillingException(503, BillingErrorCodes.ProviderNotConfigured, "Webhook processing is not configured.");

        if (!StripeSignatureVerifier.Verify(payload, signatureHeader, _options.WebhookSecret, _clock.UtcNow, StripeSignatureVerifier.DefaultTolerance))
            throw new BillingException(400, BillingErrorCodes.InvalidSignature, "Invalid webhook signature.");

        try
        {
            using var doc = JsonDocument.Parse(payload);
            var root = doc.RootElement;
            var id = GetString(root, "id") ?? throw new JsonException("missing event id");
            var type = GetString(root, "type") ?? string.Empty;
            var obj = root.TryGetProperty("data", out var data) && data.TryGetProperty("object", out var o) ? o : default;
            var hasObject = obj.ValueKind == JsonValueKind.Object;

            string? Str(string name) => hasObject ? GetString(obj, name) : null;

            return type switch
            {
                "checkout.session.completed" or "checkout.session.async_payment_succeeded" =>
                    new BillingProviderEvent(id, type, BillingEventKind.CheckoutCompleted, Str("id"), Str("customer"), Str("subscription"), IsPaid(Str("payment_status")), null),
                "checkout.session.expired" =>
                    new BillingProviderEvent(id, type, BillingEventKind.CheckoutExpired, Str("id"), null, null, false, null),
                "invoice.payment_failed" =>
                    new BillingProviderEvent(id, type, BillingEventKind.PaymentFailed, null, Str("customer"), Str("subscription"), false, null),
                "invoice.paid" =>
                    new BillingProviderEvent(id, type, BillingEventKind.InvoicePaid, null, Str("customer"), Str("subscription"), true, hasObject ? InvoicePeriodEnd(obj) : null),
                "customer.subscription.deleted" =>
                    new BillingProviderEvent(id, type, BillingEventKind.SubscriptionCancelled, null, Str("customer"), Str("id"), false, null),
                _ => new BillingProviderEvent(id, type, BillingEventKind.Other, null, null, null, false, null)
            };
        }
        catch (JsonException)
        {
            // Signed but malformed: treat as a bad request rather than an unhandled 500.
            throw new BillingException(400, BillingErrorCodes.InvalidSignature, "Invalid webhook payload.");
        }
    }

    private async Task<JsonDocument> SendAsync(HttpMethod method, string path, HttpContent? content, string? idempotencyKey, CancellationToken ct)
    {
        if (!IsConfigured)
            throw new BillingException(503, BillingErrorCodes.ProviderNotConfigured, "Online upgrades are not available right now.");

        try
        {
            using var request = new HttpRequestMessage(method, path) { Content = content };
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _options.SecretKey);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            if (!string.IsNullOrEmpty(idempotencyKey))
                request.Headers.Add("Idempotency-Key", idempotencyKey);

            using var response = await _client.SendAsync(request, ct).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                // Status only: provider error bodies can echo request data.
                _logger.LogWarning("Billing.Provider.Error path={Path} status={Status}", path.Split('/')[0], (int)response.StatusCode);
                throw new BillingException(503, BillingErrorCodes.ProviderUnavailable, "The payment provider is unavailable. Try again shortly.");
            }

            var json = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            return JsonDocument.Parse(json);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            if (ct.IsCancellationRequested)
                throw;
            _logger.LogWarning("Billing.Provider.Unreachable path={Path} error={ErrorType}", path.Split('/')[0], ex.GetType().Name);
            throw new BillingException(503, BillingErrorCodes.ProviderUnavailable, "The payment provider is unavailable. Try again shortly.");
        }
    }

    private static ProviderCheckoutSession ParseSession(JsonElement root)
    {
        var id = GetString(root, "id") ?? throw new BillingException(503, BillingErrorCodes.ProviderUnavailable, "The payment provider returned an unexpected response.");
        var state = GetString(root, "status") switch
        {
            "complete" => ProviderSessionState.Complete,
            "expired" => ProviderSessionState.Expired,
            _ => ProviderSessionState.Open
        };
        var expires = root.TryGetProperty("expires_at", out var e) && e.ValueKind == JsonValueKind.Number
            ? DateTimeOffset.FromUnixTimeSeconds(e.GetInt64())
            : DateTimeOffset.UtcNow.AddMinutes(30);
        return new ProviderCheckoutSession(id, GetString(root, "url"), state, expires, IsPaid(GetString(root, "payment_status")),
            GetString(root, "customer"), GetString(root, "subscription"));
    }

    private static bool IsPaid(string? paymentStatus) => paymentStatus is "paid" or "no_payment_required";

    private static DateTimeOffset? InvoicePeriodEnd(JsonElement invoice)
    {
        if (invoice.TryGetProperty("lines", out var lines) && lines.TryGetProperty("data", out var data)
            && data.ValueKind == JsonValueKind.Array && data.GetArrayLength() > 0
            && data[0].TryGetProperty("period", out var period) && period.TryGetProperty("end", out var end)
            && end.ValueKind == JsonValueKind.Number)
        {
            return DateTimeOffset.FromUnixTimeSeconds(end.GetInt64());
        }
        return null;
    }

    private static string? GetString(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String
            ? v.GetString()
            : null;
}
