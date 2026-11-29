using System.Security.Cryptography;
using System.Text;
using SpocOrbit.Platform.Infrastructure.ExternalServices.Billing;
using FluentAssertions;
using Xunit;

namespace SpocOrbit.Platform.Tests.Infrastructure;

/// <summary>BE-FIX-BILL-001: the webhook signature check that gates every plan change from the provider.
/// BE-BILL-002: Stripe is disabled; these tests are kept and tagged so a CI filter can exclude them (<c>Provider!=Stripe</c>).</summary>
[Trait("Provider", "Stripe")]
public sealed class StripeSignatureVerifierTests
{
    private const string Secret = "whsec_test";
    private const string Payload = "{\"id\":\"evt_1\"}";
    private static readonly DateTimeOffset Now = new(2026, 11, 5, 10, 0, 0, TimeSpan.Zero);

    private static string Header(string payload, DateTimeOffset at)
    {
        var t = at.ToUnixTimeSeconds();
        var sig = Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(Secret), Encoding.UTF8.GetBytes($"{t}.{payload}"))).ToLowerInvariant();
        return $"t={t},v1={sig}";
    }

    [Fact]
    public void Verify_ValidSignature_ReturnsTrue() =>
        StripeSignatureVerifier.Verify(Payload, Header(Payload, Now), Secret, Now, StripeSignatureVerifier.DefaultTolerance).Should().BeTrue();

    [Fact]
    public void Verify_TamperedPayload_ReturnsFalse() =>
        StripeSignatureVerifier.Verify("{\"id\":\"evt_2\"}", Header(Payload, Now), Secret, Now, StripeSignatureVerifier.DefaultTolerance).Should().BeFalse();

    [Fact]
    public void Verify_StaleTimestamp_ReturnsFalse() =>
        StripeSignatureVerifier.Verify(Payload, Header(Payload, Now.AddHours(-1)), Secret, Now, StripeSignatureVerifier.DefaultTolerance).Should().BeFalse();

    [Fact]
    public void Verify_MissingHeader_ReturnsFalse() =>
        StripeSignatureVerifier.Verify(Payload, null, Secret, Now, StripeSignatureVerifier.DefaultTolerance).Should().BeFalse();
}
