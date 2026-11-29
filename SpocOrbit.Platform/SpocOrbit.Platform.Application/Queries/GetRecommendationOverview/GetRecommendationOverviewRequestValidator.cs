using FluentValidation;

namespace SpocOrbit.Platform.Application.Queries.GetRecommendationOverview;

public class GetRecommendationOverviewRequestValidator : AbstractValidator<GetRecommendationOverviewRequest>
{
    public GetRecommendationOverviewRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.AuditId).NotEmpty().When(x => x.AuditId.HasValue);
    }
}
