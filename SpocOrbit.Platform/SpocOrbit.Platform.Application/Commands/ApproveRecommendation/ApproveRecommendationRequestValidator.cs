using FluentValidation;

namespace SpocOrbit.Platform.Application.Commands.ApproveRecommendation;

public class ApproveRecommendationRequestValidator : AbstractValidator<ApproveRecommendationRequest>
{
    public ApproveRecommendationRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.Id).NotEmpty();
    }
}
