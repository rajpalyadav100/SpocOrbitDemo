using FluentValidation;

namespace SpocOrbit.Platform.Application.Queries.CompareRecommendationVersions;

public class CompareRecommendationVersionsRequestValidator : AbstractValidator<CompareRecommendationVersionsRequest>
{
    public CompareRecommendationVersionsRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.FromVersionId).NotEmpty();
        RuleFor(x => x.ToVersionId).NotEmpty();
        RuleFor(x => x).Must(x => x.FromVersionId != x.ToVersionId).WithMessage("Choose two different versions to compare.");
    }
}
