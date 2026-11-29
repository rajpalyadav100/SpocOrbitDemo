using FluentValidation;

namespace SpocOrbit.Platform.Application.Commands.RunOnPageCrawlNow;

/// <summary>DG-ON-017: shape checks only.</summary>
public class RunOnPageCrawlNowRequestValidator : AbstractValidator<RunOnPageCrawlNowRequest>
{
    public RunOnPageCrawlNowRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
    }
}
