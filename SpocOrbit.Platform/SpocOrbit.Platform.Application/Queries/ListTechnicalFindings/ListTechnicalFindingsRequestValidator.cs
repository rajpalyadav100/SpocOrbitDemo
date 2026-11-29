using FluentValidation;
using SpocOrbit.Platform.Application.Models.AuditHistory;

namespace SpocOrbit.Platform.Application.Queries.ListTechnicalFindings;

public class ListTechnicalFindingsRequestValidator : AbstractValidator<ListTechnicalFindingsRequest>
{
    public ListTechnicalFindingsRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x.Search).MaximumLength(200);
        RuleFor(x => x.Severity).Must(v => IsAllOrOneOf(v, "Error", "Warning", "Info")).WithMessage("Severity must be All, Error, Warning or Info.");
        // GAP-24: the tab shows the unified status (or this audit's overlay), Resolved when nothing is affected.
        RuleFor(x => x.Status).Must(v => IsAllOrOneOf(v, IssueStatuses.TabStatuses)).WithMessage("Unsupported status value.");
        RuleFor(x => x.SortBy).Must(v => string.IsNullOrWhiteSpace(v) || new[] { "ruleCode", "category", "severity", "affectedPages" }.Contains(v, StringComparer.OrdinalIgnoreCase))
            .WithMessage("Unsupported sort field.");
        RuleFor(x => x.SortDirection).Must(v => string.IsNullOrWhiteSpace(v) || new[] { "asc", "ascending", "desc", "descending" }.Contains(v, StringComparer.OrdinalIgnoreCase))
            .WithMessage("SortDirection must be ascending or descending.");
        RuleFor(x => x.Category).MaximumLength(100);
        RuleFor(x => x.RuleCode).Must(v => string.IsNullOrWhiteSpace(v) || System.Text.RegularExpressions.Regex.IsMatch(v, @"^(?i)TECH-\d{3}$"))
            .WithMessage("Rule codes look like TECH-001.");
    }

    private static bool IsAllOrOneOf(string? value, params string[] allowed) =>
        string.IsNullOrWhiteSpace(value) || value.Equals("All", StringComparison.OrdinalIgnoreCase)
        || allowed.Contains(value, StringComparer.OrdinalIgnoreCase);
}
