using FluentValidation;

namespace SpocOrbit.Platform.Application.Commands.CompleteRecommendation;

public class CompleteRecommendationRequestValidator : AbstractValidator<CompleteRecommendationRequest>
{
    public CompleteRecommendationRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.Id).NotEmpty();
    }
}
