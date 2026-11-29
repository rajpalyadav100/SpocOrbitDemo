using System.Text.RegularExpressions;
using FluentValidation;
using SpocOrbit.Platform.Application.Models.AuditHistory;
using SpocOrbit.Platform.Application.Models.Content;

namespace SpocOrbit.Platform.Application.Queries.ExportContentAnalysis;

public class ExportContentAnalysisRequestValidator : AbstractValidator<ExportContentAnalysisRequest>
{
    /// <summary>Page statuses, then (GAP-34) every issue status the tab can show, including this audit's IgnoredThisRun.</summary>
    private static readonly string[] StatusFilters =
        new[] { "Analyzed", "NotAnalyzed", "Failed", "Skipped", "Pending", "NotExtracted" }.Concat(IssueStatuses.TabStatuses).ToArray();

    public ExportContentAnalysisRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.AuditId).NotEmpty();
        RuleFor(x => x.Scope).Must(v => v.Equals(ContentExportScopes.Pages, StringComparison.OrdinalIgnoreCase)
                || v.Equals(ContentExportScopes.Issues, StringComparison.OrdinalIgnoreCase))
            .WithMessage("Scope must be pages or issues.");
        RuleFor(x => x.Search).MaximumLength(200);
        RuleFor(x => x.Category).MaximumLength(100);
        RuleFor(x => x.Status).Must(v => IsAllOrOneOf(v, StatusFilters)).WithMessage("Unsupported status value.");
        RuleFor(x => x.PageType).Must(v => IsAllOrOneOf(v, "Article", "Product", "Landing", "Service", "Utility", "General")).WithMessage("Unsupported page type.");
        RuleFor(x => x.IssueState).Must(v => IsAllOrOneOf(v, "WithIssues", "None")).WithMessage("IssueState must be All, WithIssues or None.");
        RuleFor(x => x.Severity).Must(v => IsAllOrOneOf(v, "Error", "Warning", "Info")).WithMessage("Severity must be All, Error, Warning or Info.");
        RuleFor(x => x.RuleCode).Must(v => string.IsNullOrWhiteSpace(v) || Regex.IsMatch(v, @"^(?i)CONTENT-\d{3}$"))
            .WithMessage("Rule codes look like CONTENT-001.");
    }

    private static bool IsAllOrOneOf(string? value, params string[] allowed) =>
        string.IsNullOrWhiteSpace(value) || value.Equals("All", StringComparison.OrdinalIgnoreCase)
        || allowed.Contains(value, StringComparer.OrdinalIgnoreCase);
}
