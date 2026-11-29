using FluentValidation;

namespace SpocOrbit.Platform.Application.Commands.RestoreRecommendationVersion;

public class RestoreRecommendationVersionRequestValidator : AbstractValidator<RestoreRecommendationVersionRequest>
{
    public RestoreRecommendationVersionRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.VersionId).NotEmpty();
        RuleFor(x => x.IdempotencyKey).MaximumLength(100); // GAP-31
    }
}
