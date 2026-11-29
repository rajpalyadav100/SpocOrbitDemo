using FluentValidation;

namespace SpocOrbit.Platform.Application.Queries.GetSitemapComparison;

public class GetSitemapComparisonRequestValidator : AbstractValidator<GetSitemapComparisonRequest>
{
    public GetSitemapComparisonRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.CrawlJobId).NotEmpty();
    }
}
