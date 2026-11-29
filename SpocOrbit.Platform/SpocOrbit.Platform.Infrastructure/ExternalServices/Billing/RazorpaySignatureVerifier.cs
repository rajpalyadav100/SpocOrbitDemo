using System.Security.Cryptography;
using System.Text;
using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Ports.Out;

namespace SpocOrbit.Platform.Infrastructure.ExternalServices.Billing;

/// <summary>BE-BILL-002: Razorpay HMAC-SHA256 checks (lowercase hex), compared with <see cref="CryptographicOperations.FixedTimeEquals"/>.
/// The payment signature is keyed with the API key secret; the webhook signature with the webhook secret. An empty secret never verifies.</summary>
public sealed class RazorpaySignatureVerifier : IRazorpaySignatureVerifier
{
    private readonly BillingOptions _options;

    public RazorpaySignatureVerifier(BillingOptions options) => _options = options;

    public bool VerifyPayment(string paymentId, string orderId, string? signature) =>
        Matches(_options.Razorpay.KeySecret, $"{orderId}|{paymentId}", signature);

    public bool VerifyWebhook(string rawBody, string? signature) =>
        Matches(_options.Razorpay.WebhookSecret, rawBody, signature);

    private static bool Matches(string secret, string message, string? signature)
    {
        if (string.IsNullOrEmpty(secret) || string.IsNullOrWhiteSpace(signature))
            return false;

        var expected = Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(message))).ToLowerInvariant();
        return CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(expected), Encoding.ASCII.GetBytes(signature.Trim().ToLowerInvariant()));
    }
}
