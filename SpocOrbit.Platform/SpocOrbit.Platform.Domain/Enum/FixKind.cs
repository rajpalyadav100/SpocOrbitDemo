namespace SpocOrbit.Platform.Domain.Enum;

/// <summary>What form a fix recommendation takes.</summary>
public enum FixKind
{
    /// <summary>A concrete, copy-ready code/markup snippet.</summary>
    CodeSnippet = 0,
    /// <summary>AI-generated page-specific content (title, alt text, JSON-LD, etc.).</summary>
    ContentSuggestion = 1,
    /// <summary>No safe code to offer — plain-language guidance only.</summary>
    ManualGuidance = 2
}
