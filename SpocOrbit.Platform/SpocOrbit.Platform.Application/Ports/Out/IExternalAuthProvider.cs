using SpocOrbit.Platform.Application.Models.Auth;
using SpocOrbit.Platform.Domain.Enum;

namespace SpocOrbit.Platform.Application.Ports.Out;

/// <summary>A single OAuth provider (Google, GitHub, Microsoft).</summary>
public interface IExternalAuthProvider
{
    AuthProvider Provider { get; }
    bool IsConfigured { get; }
    string BuildAuthorizationUrl(string state, string redirectUri);
    Task<ExternalUserInfo> ExchangeCodeAsync(string code, string redirectUri, CancellationToken ct = default);
}

/// <summary>Resolves a provider by name (e.g. "google").</summary>
public interface IExternalAuthProviderResolver
{
    IExternalAuthProvider? Resolve(string providerName);
}
