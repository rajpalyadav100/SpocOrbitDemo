using System.Text.RegularExpressions;
using FluentValidation;
using SpocOrbit.Platform.Application.Models.AuditHistory;
using SpocOrbit.Platform.Application.Models.Metadata;
using SpocOrbit.Platform.Application.Seo.Technical;

namespace SpocOrbit.Platform.Application.Queries.ExportMetadataAnalysis;

public class ExportMetadataAnalysisRequestValidator : AbstractValidator<ExportMetadataAnalysisRequest>
{
    public ExportMetadataAnalysisRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.AuditId).NotEmpty();
        RuleFor(x => x.Scope).Must(v => v.Equals(MetadataExportScopes.Pages, StringComparison.OrdinalIgnoreCase)
                || v.Equals(MetadataExportScopes.Issues, StringComparison.OrdinalIgnoreCase))
            .WithMessage("Scope must be pages or issues.");
        RuleFor(x => x.Search).MaximumLength(200);
        RuleFor(x => x.ContentType).MaximumLength(100);
        RuleFor(x => x.Category).MaximumLength(100);
        // GAP-24: page statuses plus the issue statuses a tab can show.
        RuleFor(x => x.Status).Must(v => IsAllOrOneOf(v, new[] { "Analyzed", "Failed", "Skipped", "Pending", "NotExtracted" }.Concat(IssueStatuses.TabStatuses).ToArray()))
            .WithMessage("Unsupported status value.");
        RuleFor(x => x.Indexability).Must(v => IsAllOrOneOf(v, TechnicalAnalysis.IndexabilityKeys.Append("Unknown").ToArray()))
            .WithMessage("Unsupported indexability value.");
        RuleFor(x => x.IssueCategory).Must(v => IsAllOrOneOf(v, "Metadata", "Heading", "None"))
            .WithMessage("IssueCategory must be All, Metadata, Heading or None.");
        RuleFor(x => x.Severity).Must(v => IsAllOrOneOf(v, "Error", "Warning", "Info")).WithMessage("Severity must be All, Error, Warning or Info.");
        RuleFor(x => x.IssueType).Must(v => IsAllOrOneOf(v, "Metadata", "Heading")).WithMessage("IssueType must be All, Metadata or Heading.");
        RuleFor(x => x.RuleCode).Must(v => string.IsNullOrWhiteSpace(v) || Regex.IsMatch(v, @"^(?i)(META|HEAD)-\d{3}$"))
            .WithMessage("Rule codes look like META-001 or HEAD-001.");
    }

    private static bool IsAllOrOneOf(string? value, params string[] allowed) =>
        string.IsNullOrWhiteSpace(value) || value.Equals("All", StringComparison.OrdinalIgnoreCase)
        || allowed.Contains(value, StringComparer.OrdinalIgnoreCase);
}
