using FluentValidation;

namespace SpocOrbit.Platform.Application.Queries.CopyRecommendation;

public class CopyRecommendationRequestValidator : AbstractValidator<CopyRecommendationRequest>
{
    public CopyRecommendationRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.Id).NotEmpty();
    }
}
