using FluentValidation;

namespace SpocOrbit.Platform.Application.Commands.DeleteRecommendation;

public class DeleteRecommendationRequestValidator : AbstractValidator<DeleteRecommendationRequest>
{
    public DeleteRecommendationRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.Id).NotEmpty();
    }
}
