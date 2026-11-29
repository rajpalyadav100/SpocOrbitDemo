using FluentValidation;

namespace SpocOrbit.Platform.Application.Queries.GetRecommendationSettings;

public class GetRecommendationSettingsRequestValidator : AbstractValidator<GetRecommendationSettingsRequest>
{
    public GetRecommendationSettingsRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
    }
}
