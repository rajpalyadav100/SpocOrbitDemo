using FluentValidation;
using SpocOrbit.Platform.Application.Models.Sitemap;

namespace SpocOrbit.Platform.Application.Queries.ListSitemapUrls;

public class ListSitemapUrlsRequestValidator : AbstractValidator<ListSitemapUrlsRequest>
{
    public ListSitemapUrlsRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.CrawlJobId).NotEmpty();
        RuleFor(x => x.SitemapId).NotEmpty();
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x.Search).MaximumLength(200);
        RuleFor(x => x.Status).Must(v => SitemapValidation.IsAllOrOneOf(v, "Valid", "Warning", "Invalid")).WithMessage("Status must be All, Valid, Warning or Invalid.");
        RuleFor(x => x.Indexability).Must(v => SitemapValidation.IsAllOrOneOf(v, SitemapValidation.Indexabilities)).WithMessage("Indexability must be All, Indexable, Noindex or Unknown.");
        RuleFor(x => x.CanonicalStatus).Must(v => SitemapValidation.IsAllOrOneOf(v, SitemapValidation.CanonicalStatuses)).WithMessage("CanonicalStatus must be All, Match, Conflict or Unavailable.");
        RuleFor(x => x.SortBy).Must(v => SitemapValidation.IsEmptyOrOneOf(v, SitemapValidation.UrlSortFields)).WithMessage("Unsupported sort field.");
        RuleFor(x => x.SortDirection).Must(v => SitemapValidation.IsEmptyOrOneOf(v, SitemapValidation.SortDirections)).WithMessage("SortDirection must be ascending or descending.");
    }
}
