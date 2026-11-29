using FluentValidation;

namespace SpocOrbit.Platform.Application.Queries.ListContentPages;

public class ListContentPagesRequestValidator : AbstractValidator<ListContentPagesRequest>
{
    public ListContentPagesRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.AuditId).NotEmpty();
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x.Search).MaximumLength(200);
        RuleFor(x => x.Status).Must(v => IsAllOrOneOf(v, "Analyzed", "NotAnalyzed", "Failed", "Skipped", "Pending", "NotExtracted")).WithMessage("Unsupported status value.");
        RuleFor(x => x.PageType).Must(v => IsAllOrOneOf(v, "Article", "Product", "Landing", "Service", "Utility", "General")).WithMessage("Unsupported page type.");
        RuleFor(x => x.IssueState).Must(v => IsAllOrOneOf(v, "WithIssues", "None")).WithMessage("IssueState must be All, WithIssues or None.");
        RuleFor(x => x.SortBy).Must(v => string.IsNullOrWhiteSpace(v)
                || new[] { "url", "title", "pageType", "wordCount", "score", "issues", "lastCrawled", "status" }.Contains(v, StringComparer.OrdinalIgnoreCase))
            .WithMessage("Unsupported sort field.");
        RuleFor(x => x.SortDirection).Must(v => string.IsNullOrWhiteSpace(v)
                || new[] { "asc", "ascending", "desc", "descending" }.Contains(v, StringComparer.OrdinalIgnoreCase))
            .WithMessage("SortDirection must be ascending or descending.");
    }

    private static bool IsAllOrOneOf(string? value, params string[] allowed) =>
        string.IsNullOrWhiteSpace(value) || value.Equals("All", StringComparison.OrdinalIgnoreCase)
        || allowed.Contains(value, StringComparer.OrdinalIgnoreCase);
}
