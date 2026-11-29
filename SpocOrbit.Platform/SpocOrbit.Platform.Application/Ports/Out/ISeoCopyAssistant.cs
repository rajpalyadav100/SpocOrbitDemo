using SpocOrbit.Platform.Application.Models.Seo;

namespace SpocOrbit.Platform.Application.Ports.Out;

/// <summary>Generates a page-specific title/meta description suggestion for an SEO finding,
/// grounded in the page's actual current content — not a generic rule-level tip.</summary>
public interface ISeoCopyAssistant
{
    /// <summary>DG-AI-001: true when at least one AI provider (AiProviders or the legacy SeoAi section) is enabled.</summary>
    bool IsConfigured => true;

    /// <summary>Returns null if the assistant is disabled/misconfigured or the call fails;
    /// the caller decides how to surface that (e.g. as a 502 to the client).</summary>
    Task<SeoCopySuggestionDto?> SuggestAsync(SeoCopySuggestionRequest request, CancellationToken ct = default);
}
