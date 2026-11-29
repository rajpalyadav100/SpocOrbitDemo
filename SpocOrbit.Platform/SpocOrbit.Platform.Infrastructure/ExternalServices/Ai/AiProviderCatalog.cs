using SpocOrbit.Platform.Application.Configuration;

namespace SpocOrbit.Platform.Infrastructure.ExternalServices.Ai;

/// <summary>DG-AI-001: a resolved call target: provider name, its settings and the model to send.</summary>
public sealed record AiTarget(string Provider, AiProviderOptions Options, string Model);

/// <summary>
/// DG-AI-001: the enabled AI providers and how a request maps onto one. Pure (no I/O) so routing is unit-testable.
/// Model names are "provider:model" for every provider except the default one, whose models stay bare so settings saved before multi-provider
/// support (bare model names) remain valid. When "AiProviders" enables no provider, the legacy <see cref="SeoAiOptions"/> endpoint becomes provider "default".
/// </summary>
public sealed class AiProviderCatalog
{
    public const string LegacyProviderName = "default";
    private const char Separator = ':';

    private readonly Dictionary<string, AiProviderOptions> _providers;
    private readonly AiProvidersOptions _options;

    public AiProviderCatalog(AiProvidersOptions options, SeoAiOptions legacy, RecommendationAiOptions recommendation)
    {
        _options = options;
        _providers = options.Providers
            .Where(p => p.Value.Enabled && !string.IsNullOrWhiteSpace(p.Value.DefaultModel)
                        && (p.Value.Kind == AiProviderKind.Anthropic || !string.IsNullOrWhiteSpace(p.Value.BaseUrl)))
            .ToDictionary(p => p.Key, p => p.Value, StringComparer.OrdinalIgnoreCase);

        if (_providers.Count == 0 && legacy.Enabled && !string.IsNullOrWhiteSpace(legacy.BaseUrl) && !string.IsNullOrWhiteSpace(legacy.Model))
        {
            _providers[LegacyProviderName] = new AiProviderOptions
            {
                Enabled = true, Kind = AiProviderKind.OpenAiCompatible, BaseUrl = legacy.BaseUrl, ApiKey = legacy.ApiKey, DefaultModel = legacy.Model,
                Models = recommendation.AllowedModels, MaxTokens = 0,
            };
        }

        DefaultProvider = _providers.ContainsKey(options.DefaultProvider) ? options.DefaultProvider
            : _providers.ContainsKey(LegacyProviderName) ? LegacyProviderName
            : _providers.Keys.FirstOrDefault();
    }

    /// <summary>Name of the provider used when nothing else applies; null when no provider is enabled (AI disabled).</summary>
    public string? DefaultProvider { get; }

    /// <summary>Every selectable model: the default provider's bare, every other provider's as "provider:model".</summary>
    public IReadOnlyList<string> AvailableModels =>
        _providers
            .OrderBy(p => string.Equals(p.Key, DefaultProvider, StringComparison.OrdinalIgnoreCase) ? 0 : 1)
            .SelectMany(p => ModelsOf(p.Value).Select(m => string.Equals(p.Key, DefaultProvider, StringComparison.OrdinalIgnoreCase) ? m : p.Key + Separator + m))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

    /// <summary>Picks the target: explicit model, then the feature route, then the default provider. Null when AI is disabled.</summary>
    public AiTarget? Resolve(string? requestedModel, string? feature)
    {
        if (DefaultProvider is null) return null;
        if (!string.IsNullOrWhiteSpace(requestedModel)) return Parse(requestedModel.Trim());
        if (feature is not null && _options.Routes.TryGetValue(feature, out var route) && !string.IsNullOrWhiteSpace(route))
            return Parse(route.Trim());
        return Default(DefaultProvider);
    }

    /// <summary>Fallback targets (each provider's default model), in configured order, skipping providers already tried.</summary>
    public IEnumerable<AiTarget> Fallbacks(string triedProvider) =>
        _options.FallbackProviders
            .Where(n => _providers.ContainsKey(n) && !string.Equals(n, triedProvider, StringComparison.OrdinalIgnoreCase))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(n => Default(n)!);

    private AiTarget? Parse(string value)
    {
        // "provider:model" or bare "provider" when the prefix is a configured provider (model names like "qwen2.5:14b" keep their colon).
        var cut = value.IndexOf(Separator);
        var head = cut < 0 ? value : value[..cut];
        if (_providers.TryGetValue(head, out var named))
        {
            var model = cut < 0 ? string.Empty : value[(cut + 1)..].Trim();
            return new AiTarget(head, named, model.Length == 0 ? named.DefaultModel : model);
        }

        // Bare model name: the default provider first (legacy behaviour), then any provider that lists it.
        var owner = _providers
            .OrderBy(p => string.Equals(p.Key, DefaultProvider, StringComparison.OrdinalIgnoreCase) ? 0 : 1)
            .FirstOrDefault(p => ModelsOf(p.Value).Contains(value, StringComparer.OrdinalIgnoreCase));
        return owner.Key is null
            ? new AiTarget(DefaultProvider!, _providers[DefaultProvider!], value)
            : new AiTarget(owner.Key, owner.Value, value);
    }

    private AiTarget? Default(string name) =>
        _providers.TryGetValue(name, out var p) ? new AiTarget(name, p, p.DefaultModel) : null;

    private static IEnumerable<string> ModelsOf(AiProviderOptions p) =>
        new[] { p.DefaultModel }.Concat(p.Models).Where(m => !string.IsNullOrWhiteSpace(m)).Select(m => m.Trim());
}
