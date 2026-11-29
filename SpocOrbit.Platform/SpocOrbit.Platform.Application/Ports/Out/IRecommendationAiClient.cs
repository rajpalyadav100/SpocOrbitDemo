namespace SpocOrbit.Platform.Application.Ports.Out;

/// <summary>BE-ON-011: why an AI call produced no content. <see cref="None"/> means content was returned.</summary>
public enum AiFailure { None, Disabled, Timeout, RateLimited, Unavailable }

/// <summary>A chat-style request. The system prompt is constant application text; the user prompt carries only delimited, length-capped, untrusted data.
/// DG-AI-001: <see cref="Model"/> may be "provider:model" to pick a provider; <see cref="Feature"/> selects a configured route when no model is given.</summary>
public sealed record RecommendationAiRequest(string SystemPrompt, string UserPrompt, string? Model, double Temperature, string? Feature = null);

/// <summary>Raw model output. <see cref="Content"/> is untrusted until validated by the caller.</summary>
public sealed record RecommendationAiResponse(string? Content, string? Model, AiFailure Failure);

/// <summary>
/// BE-ON-011.3/.4: single outbound seam to the AI providers (DG-AI-001: routed across OpenAI-compatible providers and Anthropic Claude). No tools or function calling are exposed, no credentials or tenant data are
/// ever part of the request, and the implementation never throws to the host: every failure is returned as an <see cref="AiFailure"/>.
/// </summary>
public interface IRecommendationAiClient
{
    /// <summary>Model names the provider configuration allows (used to validate settings). Never contains secrets.</summary>
    IReadOnlyList<string> AvailableModels { get; }

    Task<RecommendationAiResponse> CompleteAsync(RecommendationAiRequest request, CancellationToken ct = default);
}
