using System.Text.RegularExpressions;
using FluentValidation;
using SpocOrbit.Platform.Application.Models.AuditHistory;
using SpocOrbit.Platform.Application.Models.Technical;

namespace SpocOrbit.Platform.Application.Queries.ExportTechnicalSeo;

/// <summary>GAP-05: the same rules as ListTechnicalFindingsRequestValidator (findings) and ListTechnicalPageAnalysisRequestValidator (analysis scopes).</summary>
public class ExportTechnicalSeoRequestValidator : AbstractValidator<ExportTechnicalSeoRequest>
{
    public ExportTechnicalSeoRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.CrawlJobId).NotEmpty();
        RuleFor(x => x.Scope).Must(v => v is not null && TechnicalExportScopes.All.Contains(v, StringComparer.OrdinalIgnoreCase))
            .WithMessage("Scope must be findings, indexability, canonicals or redirects.");
        RuleFor(x => x.Search).MaximumLength(200);
        RuleFor(x => x.Category).MaximumLength(100);
        RuleFor(x => x.Severity).Must(v => IsAllOrOneOf(v, "Error", "Warning", "Info")).WithMessage("Severity must be All, Error, Warning or Info.");
        RuleFor(x => x.RuleCode).Must(v => string.IsNullOrWhiteSpace(v) || Regex.IsMatch(v, @"^(?i)TECH-\d{3}$"))
            .WithMessage("Rule codes look like TECH-001.");
        RuleFor(x => x.SortDirection).Must(v => string.IsNullOrWhiteSpace(v) || new[] { "asc", "ascending", "desc", "descending" }.Contains(v, StringComparer.OrdinalIgnoreCase))
            .WithMessage("SortDirection must be ascending or descending.");

        When(x => IsFindings(x.Scope), () =>
        {
            RuleFor(x => x.Status).Must(v => IsAllOrOneOf(v, IssueStatuses.TabStatuses)).WithMessage("Unsupported status value."); // GAP-24
            RuleFor(x => x.SortBy).Must(v => string.IsNullOrWhiteSpace(v) || new[] { "ruleCode", "category", "severity", "affectedPages" }.Contains(v, StringComparer.OrdinalIgnoreCase))
                .WithMessage("Unsupported sort field.");
        }).Otherwise(() =>
        {
            RuleFor(x => x.Status).MaximumLength(50);
            RuleFor(x => x.SortBy).Must(v => string.IsNullOrWhiteSpace(v) || v.Equals("url", StringComparison.OrdinalIgnoreCase))
                .WithMessage("Only url is sortable on this tab.");
        });
    }

    private static bool IsFindings(string? scope) => string.Equals(scope, TechnicalExportScopes.Findings, StringComparison.OrdinalIgnoreCase);

    private static bool IsAllOrOneOf(string? value, params string[] allowed) =>
        string.IsNullOrWhiteSpace(value) || value.Equals("All", StringComparison.OrdinalIgnoreCase)
        || allowed.Contains(value, StringComparer.OrdinalIgnoreCase);
}
