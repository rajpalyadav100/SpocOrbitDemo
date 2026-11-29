using FluentValidation;

namespace SpocOrbit.Platform.Application.Queries.ListRecommendationVersions;

public class ListRecommendationVersionsRequestValidator : AbstractValidator<ListRecommendationVersionsRequest>
{
    public ListRecommendationVersionsRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.Id).NotEmpty();
    }
}
