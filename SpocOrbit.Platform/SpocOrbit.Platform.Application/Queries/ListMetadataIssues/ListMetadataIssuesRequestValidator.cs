using System.Text.RegularExpressions;
using FluentValidation;
using SpocOrbit.Platform.Application.Models.AuditHistory;

namespace SpocOrbit.Platform.Application.Queries.ListMetadataIssues;

public class ListMetadataIssuesRequestValidator : AbstractValidator<ListMetadataIssuesRequest>
{
    public ListMetadataIssuesRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.AuditId).NotEmpty();
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x.Search).MaximumLength(200);
        RuleFor(x => x.Category).MaximumLength(100);
        RuleFor(x => x.Severity).Must(v => IsAllOrOneOf(v, "Error", "Warning", "Info")).WithMessage("Severity must be All, Error, Warning or Info.");
        // GAP-24: the tab shows the unified status (or this audit's overlay), Resolved when nothing is affected.
        RuleFor(x => x.Status).Must(v => IsAllOrOneOf(v, IssueStatuses.TabStatuses)).WithMessage("Unsupported status value.");
        RuleFor(x => x.IssueType).Must(v => IsAllOrOneOf(v, "Metadata", "Heading")).WithMessage("IssueType must be All, Metadata or Heading.");
        RuleFor(x => x.RuleCode).Must(v => string.IsNullOrWhiteSpace(v) || Regex.IsMatch(v, @"^(?i)(META|HEAD)-\d{3}$"))
            .WithMessage("Rule codes look like META-001 or HEAD-001.");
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
