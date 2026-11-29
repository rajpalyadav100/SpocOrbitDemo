namespace SpocOrbit.Platform.Application.Configuration;

/// <summary>Settings for the AI copy assistant that suggests page-specific titles/meta descriptions
/// (bound from the "SeoAi" config section). Works against any OpenAI-compatible chat endpoint —
/// point it at a free hosted API (e.g. Groq) or a locally self-hosted Ollama server; both speak the
/// same /chat/completions shape, so no code changes are needed to switch.</summary>
public sealed class SeoAiOptions
{
    public const string SectionName = "SeoAi";

    /// <summary>Master switch. Off by default so the app runs with zero external calls until configured.</summary>
    public bool Enabled { get; set; } = false;

    /// <summary>Base URL of an OpenAI-compatible API, e.g. "https://api.groq.com/openai/v1"
    /// or a local Ollama server "http://localhost:11434/v1".</summary>
    public string BaseUrl { get; set; } = string.Empty;

    /// <summary>Bearer token for hosted APIs. Leave empty for a local Ollama server (none required).</summary>
    public string ApiKey { get; set; } = string.Empty;

    /// <summary>Model name, e.g. "llama-3.3-70b-versatile" (Groq) or "qwen2.5:14b" (Ollama).</summary>
    public string Model { get; set; } = string.Empty;

    public int TimeoutSeconds { get; set; } = 20;

    /// <summary>How much of the live page's visible text to send as context.</summary>
    public int MaxContentChars { get; set; } = 1500;
}
