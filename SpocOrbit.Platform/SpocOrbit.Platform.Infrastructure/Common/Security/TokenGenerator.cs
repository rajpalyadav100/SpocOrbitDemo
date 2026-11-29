using System.Security.Cryptography;
using SpocOrbit.Platform.Application.Ports.Out;

namespace SpocOrbit.Platform.Infrastructure.Common.Security;

/// <summary>
/// Generates cryptographically-random opaque tokens (refresh / password-reset) and
/// stores only their SHA-256 hash, so a database leak never exposes usable tokens.
/// </summary>
public sealed class TokenGenerator : ITokenGenerator
{
    public (string Raw, string Hash) CreateToken()
    {
        var bytes = RandomNumberGenerator.GetBytes(32);
        var raw = Base64Url(bytes);
        return (raw, Hash(raw));
    }

    public string Hash(string raw)
    {
        var hash = SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(raw));
        return Convert.ToHexString(hash);
    }

    private static string Base64Url(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
