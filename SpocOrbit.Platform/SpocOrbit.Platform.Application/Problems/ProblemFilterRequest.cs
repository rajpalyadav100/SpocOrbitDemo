using SpocOrbit.Platform.Application.Accessibility;
using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Models.Problems;
using SpocOrbit.Platform.Domain.Enum;
using FluentValidation;

namespace SpocOrbit.Platform.Application.Problems;

/// <summary>Filter inputs shared by the problem list and summary requests (BE-PROB-001). Multi-value filters
/// arrive as comma-separated strings; <see cref="ProblemFilterRules"/> validates them and <see cref="ToFilters"/>
/// parses them. The organization is never part of the request — it comes from the caller's token.</summary>
public abstract class ProblemFilterRequest
{
    public Guid? WebsiteId { get; set; }
    public ProblemSource? Source { get; set; }
    public string? Category { get; set; }
    public ProblemSeverity? Severity { get; set; }
    /// <summary>Derived dashboard status (New/Confirmed/Regressed/Resolved/Ignored) — unchanged from DG-PROB-001.</summary>
    public ProblemStatus? Status { get; set; }
    public string? Search { get; set; }

    /// <summary>CSV of website ids (≤ 50), each of which must belong to the caller's organization.</summary>
    public string? WebsiteIds { get; set; }
    /// <summary>CSV of sources (Seo, Accessibility).</summary>
    public string? Sources { get; set; }
    /// <summary>CSV of severities (Info, Warning, Error).</summary>
    public string? Severities { get; set; }
    /// <summary>CSV of change statuses. Empty = current problems (everything except Resolved).</summary>
    public string? Changes { get; set; }
    /// <summary>CSV of workflow statuses (Open, Resolved, Ignored).</summary>
    public string? WorkflowStatuses { get; set; }
    /// <summary>CSV of rule codes (≤ 20).</summary>
    public string? RuleCodes { get; set; }
    /// <summary><c>Automated</c> or <c>NeedsReview</c>.</summary>
    public string? ReviewType { get; set; }

    public ProblemFilters ToFilters(string? sort = null) => new(
        WebsiteId, Source, Category, Severity, Status, string.IsNullOrWhiteSpace(Search) ? null : Search.Trim(),
        WebsiteIds: ProblemFilterRules.Split(WebsiteIds).Select(id => Guid.Parse(id)).ToList(),
        Sources: ProblemFilterRules.Split(Sources).Select(e => Enum.Parse<ProblemSource>(e)).ToList(),
        Severities: ProblemFilterRules.Split(Severities).Select(e => Enum.Parse<ProblemSeverity>(e)).ToList(),
        Changes: ProblemFilterRules.Split(Changes),
        WorkflowStatuses: ProblemFilterRules.Split(WorkflowStatuses).Select(e => Enum.Parse<FindingStatus>(e)).ToList(),
        RuleCodes: ProblemFilterRules.Split(RuleCodes),
        ReviewType: string.IsNullOrWhiteSpace(ReviewType) ? null : ReviewType,
        Sort: sort);
}

/// <summary>Validation shared by the list and summary requests. Failures surface as the repo's standard 422.</summary>
public static class ProblemFilterRules
{
    private static readonly string[] SortKeys = { "severity", "firstSeen", "website", "category", "rule", "url", "occurrences", "change" };

    public static List<string> Split(string? csv) =>
        (csv ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();

    public static void Apply<T>(AbstractValidator<T> v) where T : ProblemFilterRequest
    {
        v.RuleFor(x => x.Search)
            .Must(s => string.IsNullOrWhiteSpace(s)
                || (s.Trim().Length >= ProblemLimits.MinSearchLength && s.Trim().Length <= ProblemLimits.MaxSearchLength))
            .WithMessage($"PROBLEMS.SEARCH_LENGTH: search must be {ProblemLimits.MinSearchLength}-{ProblemLimits.MaxSearchLength} characters.");

        v.RuleFor(x => x.WebsiteIds)
            .Must(s => Split(s).All(id => Guid.TryParse(id, out _)) && Split(s).Count <= ProblemLimits.MaxWebsiteFilter)
            .WithMessage($"websiteIds must be at most {ProblemLimits.MaxWebsiteFilter} valid ids.");

        v.RuleFor(x => x.Sources).Must(s => Split(s).All(e => Enum.TryParse<ProblemSource>(e, out _)))
            .WithMessage("sources must be Seo and/or Accessibility.");
        v.RuleFor(x => x.Severities).Must(s => Split(s).All(e => Enum.TryParse<ProblemSeverity>(e, out _)))
            .WithMessage("severities must be Info, Warning and/or Error.");
        v.RuleFor(x => x.WorkflowStatuses).Must(s => Split(s).All(e => Enum.TryParse<FindingStatus>(e, out _)))
            .WithMessage("workflowStatuses must be Open, Resolved and/or Ignored.");
        v.RuleFor(x => x.Changes).Must(s => Split(s).All(e => Enum.TryParse<ComparisonClassification>(e, out var c) && Enum.IsDefined(c)))
            .WithMessage("changes must be Baseline, New, Unchanged, Regressed, Resolved and/or NotRechecked.");

        v.RuleFor(x => x.RuleCodes)
            .Must(s => Split(s).Count <= ProblemLimits.MaxRuleFilter && Split(s).All(c => c.Length <= 100))
            .WithMessage($"ruleCodes must be at most {ProblemLimits.MaxRuleFilter} codes.");

        v.RuleFor(x => x.ReviewType)
            .Must(s => string.IsNullOrWhiteSpace(s) || s == A11yReviewType.Automated || s == A11yReviewType.NeedsReview)
            .WithMessage("reviewType must be Automated or NeedsReview.");
    }

    public static bool IsValidSort(string? sort) =>
        Split(sort).All(token => SortKeys.Contains(token.TrimStart('-'), StringComparer.OrdinalIgnoreCase));
}
