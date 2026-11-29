using FluentValidation;

namespace SpocOrbit.Platform.Application.Commands.DismissRecommendation;

public class DismissRecommendationRequestValidator : AbstractValidator<DismissRecommendationRequest>
{
    public DismissRecommendationRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.Id).NotEmpty();
    }
}
