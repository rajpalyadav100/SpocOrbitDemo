using FluentValidation;
using SpocOrbit.Platform.Application.Seo.Technical;

namespace SpocOrbit.Platform.Application.Queries.ListMetadataPages;

public class ListMetadataPagesRequestValidator : AbstractValidator<ListMetadataPagesRequest>
{
    public ListMetadataPagesRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.AuditId).NotEmpty();
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x.Search).MaximumLength(200);
        RuleFor(x => x.ContentType).MaximumLength(100);
        RuleFor(x => x.Status).Must(v => IsAllOrOneOf(v, "Analyzed", "Failed", "Skipped", "Pending", "NotExtracted"))
            .WithMessage("Status must be All, Analyzed, Failed, Skipped, Pending or NotExtracted.");
        RuleFor(x => x.Indexability).Must(v => IsAllOrOneOf(v, TechnicalAnalysis.IndexabilityKeys.Append("Unknown").ToArray()))
            .WithMessage("Unsupported indexability value.");
        RuleFor(x => x.IssueCategory).Must(v => IsAllOrOneOf(v, "Metadata", "Heading", "None"))
            .WithMessage("IssueCategory must be All, Metadata, Heading or None.");
        RuleFor(x => x.SortBy).Must(v => string.IsNullOrWhiteSpace(v)
                || new[] { "url", "title", "canonical", "indexability", "issues", "wordCount", "lastCrawled", "status" }.Contains(v, StringComparer.OrdinalIgnoreCase))
            .WithMessage("Unsupported sort field.");
        RuleFor(x => x.SortDirection).Must(v => string.IsNullOrWhiteSpace(v)
                || new[] { "asc", "ascending", "desc", "descending" }.Contains(v, StringComparer.OrdinalIgnoreCase))
            .WithMessage("SortDirection must be ascending or descending.");
    }

    private static bool IsAllOrOneOf(string? value, params string[] allowed) =>
        string.IsNullOrWhiteSpace(value) || value.Equals("All", StringComparison.OrdinalIgnoreCase)
        || allowed.Contains(value, StringComparer.OrdinalIgnoreCase);
}
