using FluentValidation;

namespace SpocOrbit.Platform.Application.Commands.CreateCrawlJob;

/// <summary>DG-ON-002: shape checks for the start-crawl request; seed-URL policy is enforced by the service.</summary>
public class CreateCrawlJobRequestValidator : AbstractValidator<CreateCrawlJobRequest>
{
    public CreateCrawlJobRequestValidator()
    {
        RuleFor(x => x.IdempotencyKey).MaximumLength(200);
        RuleForEach(x => x.SeedUrls!).NotEmpty().MaximumLength(2048).When(x => x.SeedUrls is not null);
    }
}
