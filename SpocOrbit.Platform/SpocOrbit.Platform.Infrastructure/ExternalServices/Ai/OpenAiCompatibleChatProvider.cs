using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Ports.Out;

namespace SpocOrbit.Platform.Infrastructure.ExternalServices.Ai;

/// <summary>
/// DG-AI-001: any OpenAI-compatible <c>/chat/completions</c> endpoint: OpenAI (https://api.openai.com/v1/), Google Gemini
/// (https://generativelanguage.googleapis.com/v1beta/openai/), xAI Grok (https://api.x.ai/v1/), DeepSeek (https://api.deepseek.com/v1/),
/// Groq, Mistral, OpenRouter or a local Ollama server. Same request shape as the former BE-ON-011 client: system + user message only, no tools.
/// </summary>
public sealed class OpenAiCompatibleChatProvider : IAiChatProvider
{
    /// <summary>Named HttpClient registered in DI (no base address, no client timeout: the router owns the per-call timeout).</summary>
    public const string HttpClientName = "AiProviders.OpenAiCompatible";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web) { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<OpenAiCompatibleChatProvider> _logger;

    public OpenAiCompatibleChatProvider(IHttpClientFactory httpClientFactory, ILogger<OpenAiCompatibleChatProvider> logger)
    {
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    public AiProviderKind Kind => AiProviderKind.OpenAiCompatible;

    public async Task<RecommendationAiResponse> SendAsync(AiTarget target, RecommendationAiRequest request, double temperature, CancellationToken ct)
    {
        if (!Uri.TryCreate(target.Options.BaseUrl.TrimEnd('/') + "/chat/completions", UriKind.Absolute, out var endpoint))
        {
            _logger.LogWarning("AI provider {Provider} has an invalid BaseUrl", target.Provider);
            return new RecommendationAiResponse(null, target.Model, AiFailure.Unavailable);
        }

        try
        {
            var body = new ChatRequest(target.Model, target.Options.SendTemperature ? temperature : null,
                target.Options.MaxTokens > 0 ? target.Options.MaxTokens : null,
                new[] { new ChatMessage("system", request.SystemPrompt), new ChatMessage("user", request.UserPrompt) });
            using var httpRequest = new HttpRequestMessage(HttpMethod.Post, endpoint) { Content = JsonContent.Create(body, options: JsonOptions) };
            if (!string.IsNullOrWhiteSpace(target.Options.ApiKey))
                httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", target.Options.ApiKey);

            var client = _httpClientFactory.CreateClient(HttpClientName);
            using var response = await client.SendAsync(httpRequest, ct).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("AI provider {Provider} returned {Status}", target.Provider, (int)response.StatusCode);
                return new RecommendationAiResponse(null, target.Model,
                    response.StatusCode == HttpStatusCode.TooManyRequests ? AiFailure.RateLimited : AiFailure.Unavailable);
            }

            var payload = await response.Content.ReadFromJsonAsync<ChatResponse>(JsonOptions, ct).ConfigureAwait(false);
            var content = payload?.Choices?.FirstOrDefault()?.Message?.Content;
            return string.IsNullOrWhiteSpace(content)
                ? new RecommendationAiResponse(null, target.Model, AiFailure.Unavailable)
                : new RecommendationAiResponse(content, target.Model, AiFailure.None);
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or NotSupportedException)
        {
            _logger.LogWarning("AI provider {Provider} call failed: {ErrorType}", target.Provider, ex.GetType().Name);
            return new RecommendationAiResponse(null, target.Model, AiFailure.Unavailable);
        }
    }

    private sealed record ChatRequest(
        string Model,
        double? Temperature,
        [property: JsonPropertyName("max_tokens")] int? MaxTokens,
        ChatMessage[] Messages);

    private sealed record ChatMessage(string Role, string Content);
    private sealed class ChatResponse { public List<ChatChoice>? Choices { get; set; } }
    private sealed class ChatChoice { public ChatMessageDto? Message { get; set; } }
    private sealed class ChatMessageDto { public string? Content { get; set; } }
}
