using System.Globalization;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Models.Billing;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Application.Services;
using SpocOrbit.Platform.Domain.Abstractions;
using SpocOrbit.Platform.Domain.Constants;
using SpocOrbit.Platform.Domain.Exceptions;
using Microsoft.Extensions.Logging;

namespace SpocOrbit.Platform.Infrastructure.ExternalServices.Billing;

/// <summary>BE-BILL-002: Razorpay Orders over its REST API (Basic auth, key id + secret). The amount is always the server's plan
/// price; the browser never supplies it. Card/UPI/bank details never reach SpocOrbit. The session's provider id is the Razorpay
/// order id. Only GETs are retried: <c>POST /orders</c> is never repeated automatically (the session idempotency and "reuse the open
/// session" rules cover it). Every failure surfaces as a coded <see cref="BillingException"/>; keys, signatures and customer data are never logged.</summary>
public sealed class RazorpayBillingProvider : ISubscriptionBillingProvider
{
    public const string ProviderName = "razorpay";

    private const int GetRetries = 2;

    private readonly HttpClient _client;
    private readonly BillingOptions _options;
    private readonly IRazorpaySignatureVerifier _verifier;
    private readonly IClock _clock;
    private readonly ILogger<RazorpayBillingProvider> _logger;

    public RazorpayBillingProvider(HttpClient client, BillingOptions options, IRazorpaySignatureVerifier verifier, IClock clock,
        ILogger<RazorpayBillingProvider> logger)
    {
        _client = client;
        _options = options;
        _verifier = verifier;
        _clock = clock;
        _logger = logger;
    }

    public string Name => ProviderName;

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(_options.Razorpay.KeyId) && !string.IsNullOrWhiteSpace(_options.Razorpay.KeySecret);

    public string PublicKeyId => _options.Razorpay.KeyId;

    public string CheckoutName => _options.Providers.Razorpay.CheckoutName;

    /// <summary>Creates a Razorpay order for the server-side plan price (minor units: paise/cents).</summary>
    public async Task<ProviderCheckoutSession> CreateCheckoutSessionAsync(ProviderCheckoutRequest request, CancellationToken ct = default)
    {
        var order = new Dictionary<string, object?>
        {
            ["amount"] = ToMinorUnits(request.Amount),
            ["currency"] = request.Currency.ToUpperInvariant(),
            ["receipt"] = request.SessionId.ToString("N"),
            ["notes"] = new Dictionary<string, string>
            {
                ["organizationId"] = request.OrganizationId.ToString(),
                ["planCode"] = request.PlanCode,
                ["sessionId"] = request.SessionId.ToString()
            }
        };

        using var doc = await SendAsync(HttpMethod.Post, "orders", "orders.create", order, ct).ConfigureAwait(false);
        var id = GetString(doc.RootElement, "id") ?? throw Unexpected();
        return new ProviderCheckoutSession(id, null, ProviderSessionState.Open, request.ExpiresAt, false, null, null);
    }

    /// <summary>The "session" is the Razorpay order: <c>paid</c> means the full amount was captured.</summary>
    public async Task<ProviderCheckoutSession> GetCheckoutSessionAsync(string providerSessionId, CancellationToken ct = default)
    {
        using var doc = await SendAsync(HttpMethod.Get, $"orders/{Uri.EscapeDataString(providerSessionId)}", "orders.get", null, ct).ConfigureAwait(false);
        var root = doc.RootElement;
        var paid = GetString(root, "status") == "paid";
        return new ProviderCheckoutSession(GetString(root, "id") ?? providerSessionId, null,
            paid ? ProviderSessionState.Complete : ProviderSessionState.Open, _clock.UtcNow.AddMinutes(30), paid, null, null);
    }

    /// <summary>Razorpay prices come from the plans table (the order carries the amount), so there is nothing to look up.</summary>
    public Task<ProviderPrice> GetPriceAsync(string priceId, CancellationToken ct = default) =>
        throw new NotSupportedException("Razorpay charges the server-side plan price; no provider price is fetched.");

    public bool VerifyPayment(string paymentId, string orderId, string signature) =>
        _verifier.VerifyPayment(paymentId, orderId, signature);

    /// <summary>Razorpay events carry the id in a header, so the two-argument port method cannot be used.</summary>
    public BillingProviderEvent VerifyWebhook(string payload, string? signatureHeader) =>
        throw new InvalidOperationException("Razorpay webhooks need the event id; use VerifyWebhook(payload, signature, eventId).");

    public BillingProviderEvent VerifyWebhook(string payload, string? signatureHeader, string? eventId)
    {
        if (string.IsNullOrWhiteSpace(_options.Razorpay.WebhookSecret))
            throw new BillingException(503, BillingErrorCodes.ProviderNotConfigured, "Webhook processing is not configured.");

        if (!_verifier.VerifyWebhook(payload, signatureHeader))
            throw new BillingException(400, BillingErrorCodes.InvalidSignature, "Invalid webhook signature.");
        if (string.IsNullOrWhiteSpace(eventId))
            throw new BillingException(400, BillingErrorCodes.InvalidSignature, "Missing webhook event id.");

        try
        {
            using var doc = JsonDocument.Parse(payload);
            var root = doc.RootElement;
            var type = GetString(root, "event") ?? string.Empty;
            var body = Get(root, "payload");
            var order = Get(Get(body, "order"), "entity");
            var payment = Get(Get(body, "payment"), "entity");

            var orderId = GetString(order, "id") ?? GetString(payment, "order_id");
            var organizationId = Guid.TryParse(GetString(Get(order, "notes"), "organizationId") ?? GetString(Get(payment, "notes"), "organizationId"), out var org)
                ? org
                : (Guid?)null;

            return type switch
            {
                "order.paid" or "payment.captured" =>
                    new BillingProviderEvent(eventId, type, BillingEventKind.SubscriptionActive, orderId, null, null, true, null, organizationId),
                "payment.failed" =>
                    new BillingProviderEvent(eventId, type, BillingEventKind.SessionPaymentFailed, orderId, null, null, false, null, organizationId),
                _ => new BillingProviderEvent(eventId, type, BillingEventKind.Other, null, null, null, false, null)
            };
        }
        catch (JsonException)
        {
            // Signed but malformed: a bad request rather than an unhandled 500.
            throw new BillingException(400, BillingErrorCodes.InvalidSignature, "Invalid webhook payload.");
        }
    }

    /// <summary>Major units to minor units (two-decimal currencies such as INR and USD).</summary>
    private static long ToMinorUnits(decimal amount) => (long)Math.Round(amount * 100m, MidpointRounding.AwayFromZero);

    private async Task<JsonDocument> SendAsync(HttpMethod method, string path, string operation, object? body, CancellationToken ct)
    {
        if (!IsConfigured)
            throw new BillingException(503, BillingErrorCodes.ProviderNotConfigured, "Online upgrades are not available right now.");

        var attempts = method == HttpMethod.Get ? GetRetries + 1 : 1;
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                using var request = new HttpRequestMessage(method, path);
                if (body is not null)
                    request.Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json");
                request.Headers.Authorization = new AuthenticationHeaderValue("Basic",
                    Convert.ToBase64String(Encoding.UTF8.GetBytes($"{_options.Razorpay.KeyId}:{_options.Razorpay.KeySecret}")));
                request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

                using var response = await _client.SendAsync(request, ct).ConfigureAwait(false);
                var text = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
                if (response.IsSuccessStatusCode)
                    return JsonDocument.Parse(text);

                var status = (int)response.StatusCode;
                var (code, description) = ReadError(text);
                BillingMetrics.RecordApiError(operation, code ?? status.ToString(CultureInfo.InvariantCulture));
                _logger.LogWarning("Billing.Razorpay.ApiError operation={Operation} status={Status} code={Code} description={Description}",
                    operation, status, code, description);

                if (status >= 500 || status == 429)
                {
                    if (attempt < attempts)
                    {
                        await Task.Delay(TimeSpan.FromMilliseconds(200 * attempt), ct).ConfigureAwait(false);
                        continue;
                    }
                    throw Unavailable();
                }
                throw new BillingException(502, BillingErrorCodes.ProviderError, "The payment provider could not process the request.");
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
            {
                if (ct.IsCancellationRequested)
                    throw;
                if (attempt < attempts)
                {
                    await Task.Delay(TimeSpan.FromMilliseconds(200 * attempt), ct).ConfigureAwait(false);
                    continue;
                }
                BillingMetrics.RecordApiError(operation, "network");
                _logger.LogWarning("Billing.Razorpay.Unreachable operation={Operation} error={ErrorType}", operation, ex.GetType().Name);
                throw Unavailable();
            }
        }
    }

    /// <summary>Razorpay error body: <c>{"error":{"code","description","reason"}}</c>. Description is trimmed before logging.</summary>
    private static (string? Code, string? Description) ReadError(string body)
    {
        try
        {
            using var doc = JsonDocument.Parse(body);
            var error = Get(doc.RootElement, "error");
            var description = GetString(error, "description");
            return (GetString(error, "code"), description is { Length: > 200 } ? description[..200] : description);
        }
        catch (JsonException)
        {
            return (null, null);
        }
    }

    private static BillingException Unavailable() =>
        new(503, BillingErrorCodes.ProviderUnavailable, "The payment provider is unavailable. Try again shortly.");

    private static BillingException Unexpected() =>
        new(503, BillingErrorCodes.ProviderUnavailable, "The payment provider returned an unexpected response.");

    private static JsonElement Get(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var v) ? v : default;

    private static string? GetString(JsonElement element, string name) =>
        Get(element, name) is { ValueKind: JsonValueKind.String } v ? v.GetString() : null;
}
