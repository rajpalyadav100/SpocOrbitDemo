using FluentValidation;

namespace SpocOrbit.Platform.Application.Queries.GetTechnicalSummary;

public class GetTechnicalSummaryRequestValidator : AbstractValidator<GetTechnicalSummaryRequest>
{
    public GetTechnicalSummaryRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.CrawlJobId).Must(id => id is null || id != Guid.Empty).WithMessage("crawlJobId must be a valid id.");
    }
}
