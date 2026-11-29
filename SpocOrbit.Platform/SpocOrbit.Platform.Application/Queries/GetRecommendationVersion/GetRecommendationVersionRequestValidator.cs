using FluentValidation;

namespace SpocOrbit.Platform.Application.Queries.GetRecommendationVersion;

public class GetRecommendationVersionRequestValidator : AbstractValidator<GetRecommendationVersionRequest>
{
    public GetRecommendationVersionRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.VersionId).NotEmpty();
    }
}
