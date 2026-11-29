using FluentValidation;

namespace SpocOrbit.Platform.Application.Queries.GetRecommendationRelatedIssues;

public class GetRecommendationRelatedIssuesRequestValidator : AbstractValidator<GetRecommendationRelatedIssuesRequest>
{
    public GetRecommendationRelatedIssuesRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.Id).NotEmpty();
    }
}
