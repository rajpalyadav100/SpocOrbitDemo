using SpocOrbit.Platform.Application.Ports.Out;

namespace SpocOrbit.Platform.Infrastructure.Http.OAuth;

/// <summary>Picks a configured OAuth provider by its URL name (google / github / microsoft).</summary>
public sealed class ExternalAuthProviderResolver : IExternalAuthProviderResolver
{
    private readonly Dictionary<string, IExternalAuthProvider> _providers;

    public ExternalAuthProviderResolver(IEnumerable<IExternalAuthProvider> providers) =>
        _providers = providers.ToDictionary(p => p.Provider.ToString().ToLowerInvariant(), p => p);

    public IExternalAuthProvider? Resolve(string providerName)
    {
        var key = providerName.Trim().ToLowerInvariant();
        return _providers.TryGetValue(key, out var provider) && provider.IsConfigured ? provider : null;
    }
}
