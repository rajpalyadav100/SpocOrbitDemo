using System.Text.RegularExpressions;
using FluentValidation;
using SpocOrbit.Platform.Application.Models.AuditHistory;

namespace SpocOrbit.Platform.Application.Queries.ListContentIssues;

public class ListContentIssuesRequestValidator : AbstractValidator<ListContentIssuesRequest>
{
    public ListContentIssuesRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.AuditId).NotEmpty();
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x.Search).MaximumLength(200);
        RuleFor(x => x.Category).MaximumLength(100);
        RuleFor(x => x.Severity).Must(v => IsAllOrOneOf(v, "Error", "Warning", "Info")).WithMessage("Severity must be All, Error, Warning or Info.");
        // GAP-18 / GAP-34: every status the tab can show (including this audit's IgnoredThisRun) can be filtered.
        RuleFor(x => x.Status).Must(v => IsAllOrOneOf(v, IssueStatuses.TabStatuses))
            .WithMessage("Status must be All, Open, InReview, Accepted, Ignored, Fixed, Resolved or IgnoredThisRun.");
        RuleFor(x => x.RuleCode).Must(v => string.IsNullOrWhiteSpace(v) || Regex.IsMatch(v, @"^(?i)CONTENT-\d{3}$"))
            .WithMessage("Rule codes look like CONTENT-001.");
        RuleFor(x => x.SortBy).Must(v => string.IsNullOrWhiteSpace(v)
                || new[] { "ruleCode", "severity", "affectedPages", "category", "status" }.Contains(v, StringComparer.OrdinalIgnoreCase))
            .WithMessage("Unsupported sort field.");
        RuleFor(x => x.SortDirection).Must(v => string.IsNullOrWhiteSpace(v)
                || new[] { "asc", "ascending", "desc", "descending" }.Contains(v, StringComparer.OrdinalIgnoreCase))
            .WithMessage("SortDirection must be ascending or descending.");
    }

    private static bool IsAllOrOneOf(string? value, params string[] allowed) =>
        string.IsNullOrWhiteSpace(value) || value.Equals("All", StringComparison.OrdinalIgnoreCase)
        || allowed.Contains(value, StringComparer.OrdinalIgnoreCase);
}
