using FluentValidation;

namespace SpocOrbit.Platform.Application.Queries.GetSitemapSource;

/// <summary>Design gap 7: every id is required.</summary>
public class GetSitemapSourceRequestValidator : AbstractValidator<GetSitemapSourceRequest>
{
    public GetSitemapSourceRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.CrawlJobId).NotEmpty();
        RuleFor(x => x.SitemapId).NotEmpty();
    }
}
