using FluentValidation;
using SpocOrbit.Platform.Application.Cms;

namespace SpocOrbit.Platform.Application.Queries.ListCmsEligibleRecommendations;

public class ListCmsEligibleRecommendationsRequestValidator : AbstractValidator<ListCmsEligibleRecommendationsRequest>
{
    public ListCmsEligibleRecommendationsRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.ConnectionId).NotEmpty();
    }
}
