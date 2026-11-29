using System.Collections.Concurrent;
using Anthropic;
using Anthropic.Exceptions;
using Anthropic.Models.Beta;
using Anthropic.Models.Beta.Messages;
using Microsoft.Extensions.Logging;
using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Ports.Out;

namespace SpocOrbit.Platform.Infrastructure.ExternalServices.Ai;

/// <summary>
/// DG-AI-001: Anthropic Claude through the official Anthropic SDK (Messages API). No temperature is sent (current Claude models reject sampling
/// parameters). On models that support it, a safety refusal is re-served by a fallback model inside the same call (server-side fallback). A refusal
/// that still comes back, or output cut off at max_tokens, is reported as <see cref="AiFailure.Unavailable"/> so no truncated content is used.
/// </summary>
public sealed class AnthropicChatProvider : IAiChatProvider
{
    // Models that accept the server-side refusal fallback (first-party API).
    private static readonly string[] FallbackCapableModels = { "claude-fable-5", "claude-mythos-5", "claude-opus-5", "claude-sonnet-5-5" };

    private readonly ConcurrentDictionary<(string Key, string BaseUrl), AnthropicClient> _clients = new();
    private readonly ILogger<AnthropicChatProvider> _logger;

    public AnthropicChatProvider(ILogger<AnthropicChatProvider> logger) => _logger = logger;

    public AiProviderKind Kind => AiProviderKind.Anthropic;

    public async Task<RecommendationAiResponse> SendAsync(AiTarget target, RecommendationAiRequest request, double temperature, CancellationToken ct)
    {
        var o = target.Options;
        var client = _clients.GetOrAdd((o.ApiKey, o.BaseUrl), static k =>
            string.IsNullOrWhiteSpace(k.BaseUrl) ? new AnthropicClient { ApiKey = k.Key } : new AnthropicClient { ApiKey = k.Key, BaseUrl = k.BaseUrl });

        var useFallback = o.RefusalFallback && FallbackCapableModels.Any(m => target.Model.StartsWith(m, StringComparison.OrdinalIgnoreCase));
        var parameters = new MessageCreateParams
        {
            Model = target.Model,
            MaxTokens = o.MaxTokens > 0 ? o.MaxTokens : 16000,
            System = request.SystemPrompt,
            Messages = [new BetaUserMessageParam { Content = request.UserPrompt }],
        };
        if (useFallback)
            parameters = parameters with { Betas = [AnthropicBeta.ServerSideFallback2026_07_01], Fallbacks = new Default() };

        try
        {
            var response = await client.Beta.Messages.Create(parameters, ct).ConfigureAwait(false);

            if (response.StopReason == BetaStopReason.Refusal)
            {
                _logger.LogWarning("AI provider {Provider} declined the request (refusal)", target.Provider);
                return new RecommendationAiResponse(null, target.Model, AiFailure.Unavailable);
            }
            if (response.StopReason == BetaStopReason.MaxTokens)
            {
                _logger.LogWarning("AI provider {Provider} output hit max_tokens ({MaxTokens}); discarded", target.Provider, parameters.MaxTokens);
                return new RecommendationAiResponse(null, target.Model, AiFailure.Unavailable);
            }

            var text = string.Concat(response.Content.Select(b => b.Value).OfType<BetaTextBlock>().Select(t => t.Text));
            return string.IsNullOrWhiteSpace(text)
                ? new RecommendationAiResponse(null, target.Model, AiFailure.Unavailable)
                : new RecommendationAiResponse(text, target.Model, AiFailure.None);
        }
        catch (AnthropicRateLimitException)
        {
            _logger.LogWarning("AI provider {Provider} returned {Status}", target.Provider, 429);
            return new RecommendationAiResponse(null, target.Model, AiFailure.RateLimited);
        }
        catch (AnthropicUnauthorizedException)
        {
            _logger.LogWarning("AI provider {Provider} rejected the API key", target.Provider);
            return new RecommendationAiResponse(null, target.Model, AiFailure.Unavailable);
        }
        catch (AnthropicException ex)
        {
            _logger.LogWarning("AI provider {Provider} call failed: {ErrorType}", target.Provider, ex.GetType().Name);
            return new RecommendationAiResponse(null, target.Model, AiFailure.Unavailable);
        }
    }
}
