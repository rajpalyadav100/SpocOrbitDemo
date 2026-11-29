using FluentValidation;

namespace SpocOrbit.Platform.Application.Commands.RunSitemapValidation;

public class RunSitemapValidationRequestValidator : AbstractValidator<RunSitemapValidationRequest>
{
    public RunSitemapValidationRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.CrawlJobId).NotEmpty();
    }
}
