using System.Security.Cryptography;
using System.Text;
using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Infrastructure.ExternalServices.Billing;
using FluentAssertions;
using Xunit;

namespace SpocOrbit.Platform.Tests.Infrastructure;

/// <summary>BE-BILL-002: the Razorpay payment and webhook signature checks that gate every plan change.</summary>
public sealed class RazorpaySignatureVerifierTests
{
    private const string KeySecret = "key_secret_test";
    private const string WebhookSecret = "whsec_rz_test";
    private const string Body = "{\"event\":\"subscription.activated\"}";

    private static RazorpaySignatureVerifier Verifier() => new(new BillingOptions
    {
        Razorpay = new RazorpaySecretsOptions { KeyId = "rzp_test_1", KeySecret = KeySecret, WebhookSecret = WebhookSecret }
    });

    private static string Hmac(string secret, string message) =>
        Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(message))).ToLowerInvariant();

    [Fact]
    public void VerifyPayment_ValidSignature_ReturnsTrue() =>
        Verifier().VerifyPayment("pay_1", "order_1", Hmac(KeySecret, "order_1|pay_1")).Should().BeTrue();

    [Fact]
    public void VerifyPayment_TamperedPaymentOrOrderId_ReturnsFalse()
    {
        var signature = Hmac(KeySecret, "order_1|pay_1");
        Verifier().VerifyPayment("pay_2", "order_1", signature).Should().BeFalse();
        Verifier().VerifyPayment("pay_1", "order_2", signature).Should().BeFalse();
    }

    [Fact]
    public void VerifyPayment_SignedWithWebhookSecret_ReturnsFalse() =>
        Verifier().VerifyPayment("pay_1", "order_1", Hmac(WebhookSecret, "order_1|pay_1")).Should().BeFalse();

    [Fact]
    public void VerifyWebhook_ValidSignatureOverRawBody_ReturnsTrue() =>
        Verifier().VerifyWebhook(Body, Hmac(WebhookSecret, Body)).Should().BeTrue();

    [Fact]
    public void VerifyWebhook_ModifiedBodyMissingOrEmptySecret_ReturnsFalse()
    {
        var signature = Hmac(WebhookSecret, Body);
        Verifier().VerifyWebhook(Body + " ", signature).Should().BeFalse();
        Verifier().VerifyWebhook(Body, null).Should().BeFalse();
        new RazorpaySignatureVerifier(new BillingOptions()).VerifyWebhook(Body, Hmac(string.Empty, Body)).Should().BeFalse("an unset secret never verifies");
    }
}
