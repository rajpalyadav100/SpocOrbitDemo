using SpocOrbit.Platform.Application.Models.Cms;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Domain.Exceptions;

namespace SpocOrbit.Platform.Application.Cms;

/// <summary>
/// BE-ON-015: the registered CMS provider adapters and their capabilities. A provider without an adapter is listed as unavailable and rejected
/// by <see cref="Resolve(string)"/>, so unsupported providers and fields never reach a CMS call.
/// </summary>
public sealed class CmsProviderRegistry
{
    private readonly IReadOnlyDictionary<CmsProvider, ICmsProviderAdapter> _adapters;

    public CmsProviderRegistry(IEnumerable<ICmsProviderAdapter> adapters) => _adapters = adapters.ToDictionary(a => a.Provider);

    public IReadOnlyList<CmsProviderDto> List() =>
        System.Enum.GetValues<CmsProvider>().Select(p => _adapters.TryGetValue(p, out var a)
            ? new CmsProviderDto(p.ToString(), p.ToString(), true, a.Capabilities.Fields.Select(f => f.ToString()).ToList(), a.Capabilities.SupportsRollback)
            : new CmsProviderDto(p.ToString(), p.ToString(), false, Array.Empty<string>(), false)).ToList();

    /// <summary>The adapter for the provider name; a ValidationException when the provider is unknown or has no adapter.</summary>
    public ICmsProviderAdapter Resolve(string? provider)
    {
        if (!System.Enum.TryParse<CmsProvider>(provider, ignoreCase: true, out var parsed) || !System.Enum.IsDefined(parsed) || !_adapters.TryGetValue(parsed, out var adapter))
        {
            throw new ValidationException(new Dictionary<string, string[]> { ["provider"] = new[] { "The CMS provider is not supported." } });
        }
        return adapter;
    }
}
