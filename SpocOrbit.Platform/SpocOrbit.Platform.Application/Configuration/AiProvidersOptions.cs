namespace SpocOrbit.Platform.Application.Configuration;

/// <summary>DG-AI-001: wire protocol a configured AI provider speaks.</summary>
public enum AiProviderKind
{
    /// <summary>OpenAI-style <c>/chat/completions</c>: OpenAI, Google Gemini, xAI Grok, DeepSeek, Groq, Mistral, OpenRouter, Ollama, ...</summary>
    OpenAiCompatible,

    /// <summary>Anthropic Claude through the official Anthropic SDK (Messages API).</summary>
    Anthropic,
}

/// <summary>
/// DG-AI-001: several AI providers side by side (section "AiProviders"). Each provider is keyed by a short name (e.g. "openai", "gemini", "grok",
/// "deepseek", "claude") that callers and settings use as a model prefix: "claude:claude-opus-5-5". API keys are secrets and belong in user-secrets or
/// environment variables (<c>AiProviders__Providers__openai__ApiKey</c>), never in appsettings. When no provider is enabled, the legacy
/// <see cref="SeoAiOptions"/> endpoint is used as the single provider "default", so existing configuration keeps working unchanged.
/// </summary>
public sealed class AiProvidersOptions
{
    public const string SectionName = "AiProviders";

    /// <summary>Name of the provider used when a request names no model and its feature has no route.</summary>
    public string DefaultProvider { get; set; } = string.Empty;

    /// <summary>Providers tried in order (with their default model) when the chosen provider times out, rate-limits or is unavailable.</summary>
    public string[] FallbackProviders { get; set; } = Array.Empty<string>();

    /// <summary>Per-feature routing, feature name to "provider:model" or "provider" (e.g. "Content": "claude:claude-opus-5-5").
    /// Feature names: Content, Strategy, Competitor, Performance, Agent, Recommendation, SeoCopy.</summary>
    public Dictionary<string, string> Routes { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Configured providers by name.</summary>
    public Dictionary<string, AiProviderOptions> Providers { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}

/// <summary>DG-AI-001: one AI provider endpoint. Holds no secret in appsettings; <see cref="ApiKey"/> comes from user-secrets / environment.</summary>
public sealed class AiProviderOptions
{
    /// <summary>Off providers are never called and their models are not offered.</summary>
    public bool Enabled { get; set; } = false;

    public AiProviderKind Kind { get; set; } = AiProviderKind.OpenAiCompatible;

    /// <summary>API base URL, e.g. "https://api.openai.com/v1/". Optional for <see cref="AiProviderKind.Anthropic"/> (the SDK default is used).</summary>
    public string BaseUrl { get; set; } = string.Empty;

    /// <summary>Secret. Set through user-secrets or <c>AiProviders__Providers__{name}__ApiKey</c>. Empty is allowed for a local Ollama server.</summary>
    public string ApiKey { get; set; } = string.Empty;

    /// <summary>Model used when the request does not pick one.</summary>
    public string DefaultModel { get; set; } = string.Empty;

    /// <summary>Extra models users may pick for this provider besides <see cref="DefaultModel"/>.</summary>
    public string[] Models { get; set; } = Array.Empty<string>();

    /// <summary>Per-call timeout; 0 uses <see cref="RecommendationAiOptions.TimeoutSeconds"/>.</summary>
    public int TimeoutSeconds { get; set; } = 0;

    /// <summary>Output token cap (required by the Anthropic Messages API; sent as max_tokens to OpenAI-compatible providers only when &gt; 0).</summary>
    public int MaxTokens { get; set; } = 16000;

    /// <summary>OpenAI-compatible only: some models (e.g. OpenAI reasoning models) reject a temperature; set false to omit it.
    /// Anthropic never receives a temperature: current Claude models reject sampling parameters.</summary>
    public bool SendTemperature { get; set; } = true;

    /// <summary>Anthropic only: let the API re-serve a safety refusal on a fallback model (server-side fallback, first-party API only).</summary>
    public bool RefusalFallback { get; set; } = true;
}
