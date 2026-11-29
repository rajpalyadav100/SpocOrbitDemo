using FluentValidation;

namespace SpocOrbit.Platform.Application.Queries.ListPageFacts;

public class ListPageFactsRequestValidator : AbstractValidator<ListPageFactsRequest>
{
    public ListPageFactsRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.AuditId).NotEmpty();
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x.Search).MaximumLength(200);
        RuleFor(x => x.Status).Must(v => v is null || new[] { "All", "Completed", "Failed", "Pending", "Skipped" }.Contains(v, StringComparer.OrdinalIgnoreCase))
            .WithMessage("Status must be All, Completed, Failed, Pending or Skipped.");
        RuleFor(x => x.Type).Must(v => v is null || new[] { "All", "HTML", "NonHtml" }.Contains(v, StringComparer.OrdinalIgnoreCase))
            .WithMessage("Type must be All, HTML or NonHtml.");
        RuleFor(x => x.Issues).Must(v => v is null || new[] { "All", "HasIssues", "NoIssues" }.Contains(v, StringComparer.OrdinalIgnoreCase))
            .WithMessage("Issues must be All, HasIssues or NoIssues.");
        RuleFor(x => x.SortBy).Must(v => v is null || new[] { "url", "title", "wordCount", "imageCount", "h1Count", "internalLinks", "externalLinks", "status" }.Contains(v, StringComparer.OrdinalIgnoreCase))
            .WithMessage("Unsupported sort field.");
        RuleFor(x => x.SortDirection).Must(v => v is null || new[] { "asc", "ascending", "desc", "descending" }.Contains(v, StringComparer.OrdinalIgnoreCase))
            .WithMessage("SortDirection must be ascending or descending.");
    }
}
