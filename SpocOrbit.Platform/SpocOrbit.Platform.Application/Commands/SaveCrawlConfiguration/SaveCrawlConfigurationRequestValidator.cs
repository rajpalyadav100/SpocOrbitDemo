using FluentValidation;

namespace SpocOrbit.Platform.Application.Commands.SaveCrawlConfiguration;

/// <summary>Shape checks only; limits, plan entitlements and URL/domain policy are enforced by the service.</summary>
public class SaveCrawlConfigurationRequestValidator : AbstractValidator<SaveCrawlConfigurationRequest>
{
    public SaveCrawlConfigurationRequestValidator()
    {
        RuleFor(x => x.Name).MaximumLength(150);
        RuleForEach(x => x.SeedUrls!).NotEmpty().MaximumLength(2048).When(x => x.SeedUrls is not null);
        RuleForEach(x => x.AllowedDomains!).NotEmpty().MaximumLength(253).When(x => x.AllowedDomains is not null);
        // DG-ON-XXX: shape only; the service rejects unknown analysis codes.
        RuleFor(x => x.PostCrawlAnalyses!).Must(l => l.Count <= 20).When(x => x.PostCrawlAnalyses is not null)
            .WithMessage("At most 20 analyses can be listed.");
        RuleForEach(x => x.PostCrawlAnalyses!).NotEmpty().MaximumLength(50).When(x => x.PostCrawlAnalyses is not null);
    }
}
