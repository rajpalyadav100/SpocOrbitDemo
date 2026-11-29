using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Infrastructure.ExternalServices.Ai;
using Xunit;

namespace SpocOrbit.Platform.Tests.Infrastructure;

/// <summary>DG-AI-001: provider selection (model prefix, feature route, default, legacy SeoAi) and fallback across providers. No network.</summary>
public sealed class AiProviderRouterTests
{
    private static AiProvidersOptions Options() => new()
    {
        DefaultProvider = "gemini",
        FallbackProviders = new[] { "openai", "claude" },
        Routes = new(StringComparer.OrdinalIgnoreCase) { ["Content"] = "claude" },
        Providers = new(StringComparer.OrdinalIgnoreCase)
        {
            ["gemini"] = new() { Enabled = true, BaseUrl = "https://g.example/v1/", DefaultModel = "gemini-flash-latest" },
            ["openai"] = new() { Enabled = true, BaseUrl = "https://o.example/v1/", DefaultModel = "gpt-5", Models = new[] { "gpt-5-mini" } },
            ["claude"] = new() { Enabled = true, Kind = AiProviderKind.Anthropic, DefaultModel = "claude-opus-5-5" },
            ["grok"] = new() { Enabled = false, BaseUrl = "https://x.example/v1/", DefaultModel = "grok-4" },
        },
    };

    private static AiProviderCatalog Catalog(AiProvidersOptions? options = null, SeoAiOptions? legacy = null) =>
        new(options ?? Options(), legacy ?? new SeoAiOptions(), new RecommendationAiOptions());

    private static RecommendationAiRequest Request(string? model = null, string? feature = null) => new("system", "user", model, 0.4, feature);

    [Fact]
    public void Resolve_PicksExplicitPrefixThenRouteThenDefault()
    {
        var catalog = Catalog();

        catalog.Resolve("openai:gpt-5-mini", "Content")!.Should().Match<AiTarget>(t => t.Provider == "openai" && t.Model == "gpt-5-mini");
        catalog.Resolve(null, "Content")!.Should().Match<AiTarget>(t => t.Provider == "claude" && t.Model == "claude-opus-5-5");
        catalog.Resolve(null, "Strategy")!.Should().Match<AiTarget>(t => t.Provider == "gemini" && t.Model == "gemini-flash-latest");
        catalog.Resolve("gpt-5-mini", null)!.Provider.Should().Be("openai", "a bare model listed by one provider goes to that provider");
        catalog.Resolve("grok:grok-4", null)!.Provider.Should().Be("gemini", "a disabled provider is not addressable; the text is sent as a model name to the default");
    }

    [Fact]
    public void AvailableModels_DefaultProviderBare_OthersPrefixed_DisabledHidden()
    {
        Catalog().AvailableModels.Should().BeEquivalentTo(new[] { "gemini-flash-latest", "openai:gpt-5", "openai:gpt-5-mini", "claude:claude-opus-5-5" });
    }

    [Fact]
    public void NoEnabledProvider_FallsBackToLegacySeoAiSection()
    {
        var none = new AiProvidersOptions();
        var legacy = new SeoAiOptions { Enabled = true, BaseUrl = "https://legacy.example/v1/", Model = "legacy-model" };

        var target = Catalog(none, legacy).Resolve(null, "Content");

        target!.Provider.Should().Be(AiProviderCatalog.LegacyProviderName);
        target.Model.Should().Be("legacy-model");
        Catalog(none).Resolve(null, null).Should().BeNull("with nothing configured AI stays disabled");
    }

    [Fact]
    public async Task Router_FallsBackToNextProvider_WhenPrimaryIsUnavailable()
    {
        var openAiCompatible = new FakeProvider(AiProviderKind.OpenAiCompatible, t => t.Provider == "gemini"
            ? new RecommendationAiResponse(null, t.Model, AiFailure.RateLimited)
            : new RecommendationAiResponse("{}", t.Model, AiFailure.None));
        var router = new AiProviderRouter(Catalog(), new IAiChatProvider[] { openAiCompatible, new FakeProvider(AiProviderKind.Anthropic, _ => throw new InvalidOperationException()) },
            new RecommendationAiOptions(), NullLogger<AiProviderRouter>.Instance);

        var response = await router.CompleteAsync(Request());

        response.Failure.Should().Be(AiFailure.None);
        response.Model.Should().Be("gpt-5");
        openAiCompatible.Calls.Should().Equal("gemini", "openai");
    }

    [Fact]
    public async Task Router_NeverThrows_WhenAProviderThrows()
    {
        var router = new AiProviderRouter(Catalog(new AiProvidersOptions
            {
                DefaultProvider = "claude",
                Providers = new(StringComparer.OrdinalIgnoreCase) { ["claude"] = new() { Enabled = true, Kind = AiProviderKind.Anthropic, DefaultModel = "claude-opus-5-5" } },
            }),
            new IAiChatProvider[] { new FakeProvider(AiProviderKind.Anthropic, _ => throw new InvalidOperationException("boom")) },
            new RecommendationAiOptions(), NullLogger<AiProviderRouter>.Instance);

        var response = await router.CompleteAsync(Request());

        response.Failure.Should().Be(AiFailure.Unavailable);
    }

    private sealed class FakeProvider : IAiChatProvider
    {
        private readonly Func<AiTarget, RecommendationAiResponse> _respond;
        public readonly List<string> Calls = new();

        public FakeProvider(AiProviderKind kind, Func<AiTarget, RecommendationAiResponse> respond)
        {
            Kind = kind;
            _respond = respond;
        }

        public AiProviderKind Kind { get; }

        public Task<RecommendationAiResponse> SendAsync(AiTarget target, RecommendationAiRequest request, double temperature, CancellationToken ct)
        {
            Calls.Add(target.Provider);
            return Task.FromResult(_respond(target));
        }
    }
}
