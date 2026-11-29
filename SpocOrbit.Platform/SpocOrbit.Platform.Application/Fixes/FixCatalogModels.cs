using SpocOrbit.Platform.Domain.Enum;

namespace SpocOrbit.Platform.Application.Fixes;

/// <summary>BE-FIX-001 vocabulary. Strings (not enums) because they are stored as text and returned as-is.</summary>
public static class FixTypes
{
    public const string CodeChange = "CodeChange";
    public const string ContentChange = "ContentChange";
    public const string ConfigChange = "ConfigChange";
    public const string GuidanceOnly = "GuidanceOnly";
}

public static class ConfidenceBands
{
    public const string High = "High";
    public const string Medium = "Medium";
    public const string Low = "Low";

    public static string For(int score) => score >= 80 ? High : score >= 50 ? Medium : Low;
}

public static class ReviewRequirements
{
    public const string None = "None";
    public const string Recommended = "Recommended";
    public const string Required = "Required";
}

/// <summary>How a fix may be presented. "ReadyToUse" still means "copy it and review it in your codebase" —
/// nothing is applied by the platform.</summary>
public static class FixPresentations
{
    public const string ReadyToUse = "ReadyToUse";
    public const string ReviewBeforeUse = "ReviewBeforeUse";
    public const string ManualReviewRequired = "ManualReviewRequired";
}

public static class ConfidenceFactorCodes
{
    public const string TemplateBase = "TEMPLATE_BASE";
    public const string EvidenceComplete = "EVIDENCE_COMPLETE";
    public const string EvidencePartial = "EVIDENCE_PARTIAL";
    public const string EvidenceMissing = "EVIDENCE_MISSING";
    public const string ValueDerived = "VALUE_DERIVED";
    public const string HumanContentNeeded = "HUMAN_CONTENT_NEEDED";
    public const string MayBeIntentional = "MAY_BE_INTENTIONAL";
    public const string NeedsReviewFinding = "NEEDS_REVIEW_FINDING";
    public const string UnsafeContentInEvidence = "UNSAFE_CONTENT_IN_EVIDENCE";
    public const string NotCurrent = "NOT_CURRENT";
}

public static class ReviewReasonCodes
{
    public const string LowConfidence = "LOW_CONFIDENCE";
    public const string HumanContentNeeded = "HUMAN_CONTENT_NEEDED";
    public const string MayBeIntentional = "MAY_BE_INTENTIONAL";
    public const string AxeNeedsReview = "AXE_NEEDS_REVIEW";
    public const string UnsafeEvidence = "UNSAFE_EVIDENCE";
    public const string MediumConfidence = "MEDIUM_CONFIDENCE";
    public const string ServerConfig = "SERVER_CONFIG";
    public const string AssumedValue = "ASSUMED_VALUE";
}

public sealed record PlaceholderDto(string Token, string Hint);

public sealed record CodeExampleDto(
    string Id,
    string Label,
    string Language,
    string? Before,
    bool BeforeTruncated,
    string After,
    string? Notes,
    IReadOnlyList<PlaceholderDto> Placeholders,
    string? TargetSelector);

public sealed record ReferenceDto(string Title, string Url);
public sealed record ConfidenceFactorDto(string Code, int Effect, string Text);
public sealed record ReviewReasonDto(string Code, string Text);

/// <summary>Reviewed, plain-language content for one template or rule (embedded JSON, never edited at runtime).</summary>
public sealed record FixContentEntry(string Impact, IReadOnlyList<string> Steps, IReadOnlyList<ReferenceDto> References);

/// <summary>One affected element taken from the finding's stored (already sanitized) evidence.</summary>
public sealed record FixElement(IReadOnlyList<string> Target, string Html, string? FailureSummary)
{
    public string? LastSelector => Target.Count == 0 ? null : Target[^1];
}

/// <summary>Everything a template may look at. Deterministic input only — no network, no clock.</summary>
public sealed record FixContext(
    string RuleCode,
    ProblemSource Source,
    Guid FindingId,
    string Fingerprint,
    string Url,
    string WebsiteName,
    string WebsiteUrl,
    string Description,
    string? Evidence,
    string ReviewType,
    string? ChangeStatus,
    bool IsCurrent,
    bool EvidenceTruncated,
    int TotalElementCount,
    IReadOnlyList<FixElement> Elements,
    string? HelpUrl);

/// <summary>What a template produces before scoring: examples plus the facts the calculator and classifier need.</summary>
public sealed class FixDraft
{
    public FixDraft(string fixType) => FixType = fixType;

    public string FixType { get; set; }
    public List<CodeExampleDto> Examples { get; } = new();
    public Dictionary<string, object?> Metadata { get; } = new(StringComparer.Ordinal);
    public int OtherElementsCount { get; set; }
    public List<string> OtherElementSelectors { get; } = new();

    // Facts for ConfidenceCalculator / ReviewClassifier.
    public bool EvidencePartial { get; set; }
    public bool EvidenceMissing { get; set; }
    public bool ValueDerived { get; set; }
    public bool MayBeIntentional { get; set; }
    public bool UnsafeEvidence { get; set; }
    public bool AssumedValue { get; set; }
    public bool ServerConfig { get; set; }

    public bool HasPlaceholders => Examples.Any(e => e.Placeholders.Count > 0);
}

public sealed record ConfidenceResult(int Score, string Band, IReadOnlyList<ConfidenceFactorDto> Factors);
public sealed record ReviewResult(string Requirement, IReadOnlyList<ReviewReasonDto> Reasons);

/// <summary>A versioned fix generator for one rule or rule family. Output must be deterministic: the same context
/// always produces byte-identical results (bump <see cref="Version"/> whenever the output changes).</summary>
public interface IFixTemplate
{
    string TemplateKey { get; }
    int Version { get; }
    string FixType { get; }
    int BaseConfidence { get; }
    IReadOnlyList<string> RuleCodes { get; }
    FixDraft Generate(FixContext context);
}
