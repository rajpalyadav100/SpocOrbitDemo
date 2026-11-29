using FluentValidation;

namespace SpocOrbit.Platform.Application.Queries.GetSitemapIssue;

public class GetSitemapIssueRequestValidator : AbstractValidator<GetSitemapIssueRequest>
{
    public GetSitemapIssueRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.CrawlJobId).NotEmpty();
        RuleFor(x => x.IssueId).NotEmpty();
    }
}
