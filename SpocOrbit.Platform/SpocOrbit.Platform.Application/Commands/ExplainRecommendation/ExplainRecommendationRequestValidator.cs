using FluentValidation;

namespace SpocOrbit.Platform.Application.Commands.ExplainRecommendation;

public class ExplainRecommendationRequestValidator : AbstractValidator<ExplainRecommendationRequest>
{
    public ExplainRecommendationRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.IdempotencyKey).MaximumLength(100);
    }
}
