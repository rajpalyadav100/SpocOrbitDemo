using System.Text.Json;
using SpocOrbit.Platform.Application.Models.Seo;
using SpocOrbit.Platform.Application.Ports.Out;
using Microsoft.Extensions.Logging;

namespace SpocOrbit.Platform.Infrastructure.ExternalServices.Seo;

/// <summary>DG-SEO-002: turns a page's actual current content into specific title/meta/H1/JSON-LD/alt-text suggestions.
/// DG-AI-001: sent through the multi-provider AI router (<see cref="IRecommendationAiClient"/>, feature route "SeoCopy"), so it can use
/// OpenAI, Gemini, Grok, DeepSeek, Claude or any configured provider, with the same fallback chain. Returns null on any failure.</summary>
public sealed class HttpSeoCopyAssistant : ISeoCopyAssistant
{
    /// <summary>Route name in "AiProviders:Routes".</summary>
    public const string Feature = "SeoCopy";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly IRecommendationAiClient _ai;
    private readonly ILogger<HttpSeoCopyAssistant> _logger;

    public HttpSeoCopyAssistant(IRecommendationAiClient ai, ILogger<HttpSeoCopyAssistant> logger)
    {
        _ai = ai;
        _logger = logger;
    }

    /// <inheritdoc />
    public bool IsConfigured => _ai.AvailableModels.Count > 0;

    public async Task<SeoCopySuggestionDto?> SuggestAsync(SeoCopySuggestionRequest request, CancellationToken ct = default)
    {
        try
        {
            var response = await _ai.CompleteAsync(new RecommendationAiRequest(SystemPrompt, BuildUserPrompt(request), null, 0.4, Feature), ct).ConfigureAwait(false);
            if (response.Failure != AiFailure.None || string.IsNullOrWhiteSpace(response.Content))
            {
                if (response.Failure != AiFailure.Disabled)
                    _logger.LogWarning("SEO AI copy assistant got no content: {Failure}", response.Failure);
                return null;
            }

            return ParseSuggestion(response.Content);
        }
        catch (JsonException)
        {
            _logger.LogWarning("SEO AI copy assistant could not parse the model output");
            return null;
        }
        catch (OperationCanceledException)
        {
            return null; // caller cancelled: same outcome as before (no suggestion)
        }
    }

    private const string SystemPrompt =
        "You are an SEO assistant that fixes on-page issues with real, page-specific content — never " +
        "generic advice, and never invent facts that aren't present on the page or clearly implied by its topic. " +
        "You will be told which rule fired, the issue text and its evidence.\n" +
        "ALWAYS fill howToFix: 2-5 short, concrete steps that fix this issue on this specific page (no generic SEO advice). " +
        "When the fix is a markup change in the page's HTML (e.g. Open Graph / Twitter Card meta tags, viewport, lang attribute, " +
        "canonical link, robots meta, heading or image attributes), also fill codeSnippet with ready-to-paste HTML that uses the " +
        "page's real title, description and URL; otherwise leave codeSnippet null.\n" +
        "Additionally fill these copy fields only for the rules they are about, and leave them null otherwise:\n" +
        "- SEO_TITLE_*, META-001, META-002, META-005, TECH-001, TECH-002: fill title (30-60 characters).\n" +
        "- SEO_META_DESC_*, META-003, META-004, META-006, TECH-003: fill metaDescription (50-160 characters).\n" +
        "- SEO_H1_MISSING, HEAD-001, HEAD-002, TECH-008, TECH-009: fill h1 — a single, specific heading matching the page's actual topic.\n" +
        "- SEO_STRUCTURED_DATA_*, SD-*: fill jsonLd — a single valid schema.org JSON-LD object (as a compact " +
        "JSON string, no <script> tags) using the most fitting type (e.g. LocalBusiness, Service, Article, " +
        "BreadcrumbList) based on the page's actual content. Only include properties you can support from " +
        "the given content — omit properties you'd have to guess.\n" +
        "- SEO_IMG_ALT_MISSING, IMG-001, TECH-010: fill altTexts — one entry per image URL given, with concise descriptive " +
        "alt text inferred from the filename and the surrounding page content (you cannot see the image " +
        "itself, so keep it plausible and generic rather than inventing specific visual details).\n" +
        "Reply with ONLY a JSON object, no markdown fences, no commentary, in exactly this shape: " +
        "{\"title\": null, \"metaDescription\": null, \"h1\": null, \"jsonLd\": null, " +
        "\"altTexts\": [{\"imageUrl\": \"...\", \"alt\": \"...\"}], \"howToFix\": [\"step\"], \"codeSnippet\": null, " +
        "\"rationale\": \"one short sentence\"}.";

    private static string BuildUserPrompt(SeoCopySuggestionRequest r)
    {
        var imagesBlock = r.ImagesMissingAlt is { Count: > 0 }
            ? string.Join("\n", r.ImagesMissingAlt.Select(u => $"  - {u}"))
            : "(none)";

        return $"""
                Rule: {r.RuleCode}
                Issue: {r.IssueDescription ?? "(none)"}
                Evidence: {r.Evidence ?? "(none)"}
                URL: {r.Url}
                Current title: {r.CurrentTitle ?? "(none)"}
                Current meta description: {r.CurrentMetaDescription ?? "(none)"}
                Main heading (H1): {r.H1 ?? "(none)"}
                Images missing alt text:
                {imagesBlock}
                Page content excerpt: {r.ContentExcerpt ?? "(page content unavailable)"}
                """;
    }

    /// <summary>Model output should be pure JSON, but strips code fences defensively in case it isn't.</summary>
    private static SeoCopySuggestionDto? ParseSuggestion(string content)
    {
        var trimmed = content.Trim();
        if (trimmed.StartsWith("```"))
        {
            var firstNewline = trimmed.IndexOf('\n');
            var lastFence = trimmed.LastIndexOf("```", StringComparison.Ordinal);
            if (firstNewline >= 0 && lastFence > firstNewline)
                trimmed = trimmed[(firstNewline + 1)..lastFence].Trim();
        }

        var start = trimmed.IndexOf('{');
        var end = trimmed.LastIndexOf('}');
        if (start < 0 || end < start) return null;
        trimmed = trimmed[start..(end + 1)];

        var parsed = JsonSerializer.Deserialize<SuggestionJson>(trimmed, JsonOptions);
        if (parsed is null) return null;

        var altTexts = parsed.AltTexts?
            .Where(a => !string.IsNullOrWhiteSpace(a.ImageUrl) && !string.IsNullOrWhiteSpace(a.Alt))
            .Select(a => new SeoAltTextSuggestion(a.ImageUrl!, a.Alt!))
            .ToList();

        var steps = parsed.HowToFix?.Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s.Trim()).ToList();

        return new SeoCopySuggestionDto(
            parsed.Title, parsed.MetaDescription, parsed.Rationale ?? string.Empty,
            parsed.H1, parsed.JsonLd, altTexts is { Count: > 0 } ? altTexts : null,
            steps is { Count: > 0 } ? steps : null,
            string.IsNullOrWhiteSpace(parsed.CodeSnippet) ? null : parsed.CodeSnippet.Trim());
    }

    private sealed class SuggestionJson
    {
        public string? Title { get; set; }
        public string? MetaDescription { get; set; }
        public string? H1 { get; set; }
        public string? JsonLd { get; set; }
        public List<AltTextJson>? AltTexts { get; set; }
        public List<string>? HowToFix { get; set; }
        public string? CodeSnippet { get; set; }
        public string? Rationale { get; set; }
    }

    private sealed class AltTextJson
    {
        public string? ImageUrl { get; set; }
        public string? Alt { get; set; }
    }
}
