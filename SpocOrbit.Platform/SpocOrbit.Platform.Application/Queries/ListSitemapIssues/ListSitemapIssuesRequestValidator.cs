using FluentValidation;
using SpocOrbit.Platform.Application.Models.Sitemap;

namespace SpocOrbit.Platform.Application.Queries.ListSitemapIssues;

public class ListSitemapIssuesRequestValidator : AbstractValidator<ListSitemapIssuesRequest>
{
    public ListSitemapIssuesRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.CrawlJobId).NotEmpty();
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x.Search).MaximumLength(200);
        RuleFor(x => x.Severity).Must(v => SitemapValidation.IsAllOrOneOf(v, SitemapValidation.Severities)).WithMessage("Severity must be All, Error, Warning or Info.");
        RuleFor(x => x.RuleCode).Must(SitemapValidation.IsRuleCode).WithMessage("Rule codes look like SM-001.");
        RuleFor(x => x.SortBy).Must(v => SitemapValidation.IsEmptyOrOneOf(v, SitemapValidation.IssueSortFields)).WithMessage("Unsupported sort field.");
        RuleFor(x => x.SortDirection).Must(v => SitemapValidation.IsEmptyOrOneOf(v, SitemapValidation.SortDirections)).WithMessage("SortDirection must be ascending or descending.");
    }
}
