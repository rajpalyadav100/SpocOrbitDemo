using System.Security.Cryptography;
using System.Text;

namespace SpocOrbit.Platform.Infrastructure.ExternalServices.Billing;

/// <summary>BE-FIX-BILL-001: verifies a Stripe-style webhook signature header (<c>t=&lt;unix&gt;,v1=&lt;hex hmac&gt;</c>)
/// over the raw payload, with a timestamp tolerance against replay and a constant-time comparison.</summary>
public static class StripeSignatureVerifier
{
    public static readonly TimeSpan DefaultTolerance = TimeSpan.FromMinutes(5);

    public static bool Verify(string payload, string? signatureHeader, string secret, DateTimeOffset now, TimeSpan tolerance)
    {
        if (string.IsNullOrWhiteSpace(signatureHeader) || string.IsNullOrEmpty(secret))
            return false;

        long? timestamp = null;
        var signatures = new List<string>();
        foreach (var part in signatureHeader.Split(','))
        {
            var kv = part.Split('=', 2);
            if (kv.Length != 2)
                continue;
            var name = kv[0].Trim();
            if (name == "t" && long.TryParse(kv[1], out var t))
                timestamp = t;
            else if (name == "v1")
                signatures.Add(kv[1].Trim());
        }

        if (timestamp is null || signatures.Count == 0)
            return false;
        if (Math.Abs((now - DateTimeOffset.FromUnixTimeSeconds(timestamp.Value)).TotalSeconds) > tolerance.TotalSeconds)
            return false;

        var expected = Convert.ToHexString(HMACSHA256.HashData(
            Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes($"{timestamp.Value}.{payload}"))).ToLowerInvariant();
        var expectedBytes = Encoding.ASCII.GetBytes(expected);

        return signatures.Any(s => CryptographicOperations.FixedTimeEquals(expectedBytes, Encoding.ASCII.GetBytes(s.ToLowerInvariant())));
    }
}
