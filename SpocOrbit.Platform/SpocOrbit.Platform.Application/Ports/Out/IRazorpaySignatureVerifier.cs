namespace SpocOrbit.Platform.Application.Ports.Out;

/// <summary>BE-BILL-002: HMAC-SHA256 (lowercase hex) checks for Razorpay, compared in constant time.</summary>
public interface IRazorpaySignatureVerifier
{
    /// <summary><c>HMAC_SHA256(key_secret, orderId + "|" + paymentId)</c> against the Checkout success signature.</summary>
    bool VerifyPayment(string paymentId, string orderId, string? signature);

    /// <summary><c>HMAC_SHA256(webhook_secret, rawBody)</c> against the <c>X-Razorpay-Signature</c> header.</summary>
    bool VerifyWebhook(string rawBody, string? signature);
}
