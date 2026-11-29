using FluentValidation;
using SpocOrbit.Platform.Application.Models.Sitemap;

namespace SpocOrbit.Platform.Application.Queries.ListSitemaps;

public class ListSitemapsRequestValidator : AbstractValidator<ListSitemapsRequest>
{
    public ListSitemapsRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.CrawlJobId).NotEmpty();
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x.Search).MaximumLength(200);
        RuleFor(x => x.Type).Must(v => SitemapValidation.IsAllOrOneOf(v, SitemapValidation.FileTypes)).WithMessage("Type must be All, Sitemap or SitemapIndex.");
        RuleFor(x => x.Status).Must(v => SitemapValidation.IsAllOrOneOf(v, SitemapValidation.ValidationStatuses)).WithMessage("Status must be All, Valid, Warning, Invalid or Failed.");
        RuleFor(x => x.Discovery).Must(v => SitemapValidation.IsAllOrOneOf(v, SitemapValidation.DiscoverySources)).WithMessage("Unsupported discovery source.");
        RuleFor(x => x.SortBy).Must(v => SitemapValidation.IsEmptyOrOneOf(v, SitemapValidation.SitemapSortFields)).WithMessage("Unsupported sort field.");
        RuleFor(x => x.SortDirection).Must(v => SitemapValidation.IsEmptyOrOneOf(v, SitemapValidation.SortDirections)).WithMessage("SortDirection must be ascending or descending.");
    }
}
