using FluentValidation;

namespace SpocOrbit.Platform.Application.Queries.GetSitemap;

public class GetSitemapRequestValidator : AbstractValidator<GetSitemapRequest>
{
    public GetSitemapRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.CrawlJobId).NotEmpty();
        RuleFor(x => x.SitemapId).NotEmpty();
    }
}
