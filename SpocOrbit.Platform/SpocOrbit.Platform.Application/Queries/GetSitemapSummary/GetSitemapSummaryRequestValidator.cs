using FluentValidation;

namespace SpocOrbit.Platform.Application.Queries.GetSitemapSummary;

public class GetSitemapSummaryRequestValidator : AbstractValidator<GetSitemapSummaryRequest>
{
    public GetSitemapSummaryRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.CrawlJobId).NotEmpty();
    }
}
