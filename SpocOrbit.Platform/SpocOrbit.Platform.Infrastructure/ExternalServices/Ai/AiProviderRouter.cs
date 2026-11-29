using Microsoft.Extensions.Logging;
using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Ports.Out;

namespace SpocOrbit.Platform.Infrastructure.ExternalServices.Ai;

/// <summary>
/// DG-AI-001: the single outbound AI seam (<see cref="IRecommendationAiClient"/>), now routed across several providers (OpenAI, Gemini, Grok, DeepSeek,
/// Claude, ...). Picks the target from the request model ("provider:model"), the feature route or the default provider; on a timeout, rate limit or
/// outage it tries <see cref="AiProvidersOptions.FallbackProviders"/> in order. Never throws to the host except when the caller cancels.
/// No prompts, response bodies, keys or tenant identifiers are logged: provider, model and failure kind only.
/// </summary>
public sealed class AiProviderRouter : IRecommendationAiClient
{
    private readonly AiProviderCatalog _catalog;
    private readonly IReadOnlyDictionary<AiProviderKind, IAiChatProvider> _providers;
    private readonly RecommendationAiOptions _options;
    private readonly ILogger<AiProviderRouter> _logger;

    public AiProviderRouter(AiProviderCatalog catalog, IEnumerable<IAiChatProvider> providers, RecommendationAiOptions options, ILogger<AiProviderRouter> logger)
    {
        _catalog = catalog;
        _providers = providers.ToDictionary(p => p.Kind);
        _options = options;
        _logger = logger;
    }

    public IReadOnlyList<string> AvailableModels => _catalog.AvailableModels;

    public async Task<RecommendationAiResponse> CompleteAsync(RecommendationAiRequest request, CancellationToken ct = default)
    {
        var target = _catalog.Resolve(request.Model, request.Feature);
        if (target is null) return new RecommendationAiResponse(null, null, AiFailure.Disabled);

        var temperature = Math.Clamp(request.Temperature, 0, _options.MaxTemperature);
        var response = await SendAsync(target, request, temperature, ct).ConfigureAwait(false);
        if (!IsRetryable(response.Failure)) return response;

        foreach (var fallback in _catalog.Fallbacks(target.Provider))
        {
            _logger.LogWarning("AI provider {Provider} failed with {Failure}; falling back to {Fallback}", target.Provider, response.Failure, fallback.Provider);
            var next = await SendAsync(fallback, request, temperature, ct).ConfigureAwait(false);
            if (!IsRetryable(next.Failure)) return next;
            target = fallback;
            response = next;
        }
        return response;
    }

    private async Task<RecommendationAiResponse> SendAsync(AiTarget target, RecommendationAiRequest request, double temperature, CancellationToken ct)
    {
        if (!_providers.TryGetValue(target.Options.Kind, out var provider))
            return new RecommendationAiResponse(null, target.Model, AiFailure.Disabled);

        var seconds = target.Options.TimeoutSeconds > 0 ? target.Options.TimeoutSeconds : _options.TimeoutSeconds;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(seconds));
        try
        {
            return await provider.SendAsync(target, request, temperature, timeout.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw; // the caller cancelled: nothing was charged, let the host stop the request
        }
        catch (OperationCanceledException)
        {
            _logger.LogWarning("AI provider {Provider} timed out after {Seconds}s", target.Provider, seconds);
            return new RecommendationAiResponse(null, target.Model, AiFailure.Timeout);
        }
        catch (Exception ex)
        {
            // Last-resort guard: a provider bug must not surface to the host.
            _logger.LogWarning("AI provider {Provider} call failed: {ErrorType}", target.Provider, ex.GetType().Name);
            return new RecommendationAiResponse(null, target.Model, AiFailure.Unavailable);
        }
    }

    private static bool IsRetryable(AiFailure failure) => failure is AiFailure.Timeout or AiFailure.RateLimited or AiFailure.Unavailable;
}
