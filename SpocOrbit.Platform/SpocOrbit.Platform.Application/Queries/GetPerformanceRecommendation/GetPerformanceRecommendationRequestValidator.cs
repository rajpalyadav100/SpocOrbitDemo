using FluentValidation;
using SpocOrbit.Platform.Application.Models.Performance;

namespace SpocOrbit.Platform.Application.Queries.GetPerformanceRecommendation;

public class GetPerformanceRecommendationRequestValidator : AbstractValidator<GetPerformanceRecommendationRequest>
{
    public GetPerformanceRecommendationRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.Id).NotEmpty();
    }
}
