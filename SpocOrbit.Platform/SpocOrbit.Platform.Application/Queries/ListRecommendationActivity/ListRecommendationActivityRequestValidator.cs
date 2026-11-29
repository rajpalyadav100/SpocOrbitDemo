using FluentValidation;

namespace SpocOrbit.Platform.Application.Queries.ListRecommendationActivity;

public class ListRecommendationActivityRequestValidator : AbstractValidator<ListRecommendationActivityRequest>
{
    public ListRecommendationActivityRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.Id).NotEmpty();
    }
}
