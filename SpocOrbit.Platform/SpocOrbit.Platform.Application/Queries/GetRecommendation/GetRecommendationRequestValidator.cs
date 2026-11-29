using FluentValidation;

namespace SpocOrbit.Platform.Application.Queries.GetRecommendation;

public class GetRecommendationRequestValidator : AbstractValidator<GetRecommendationRequest>
{
    public GetRecommendationRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.Id).NotEmpty();
    }
}
