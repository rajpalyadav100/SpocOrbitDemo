using FluentValidation;
using SpocOrbit.Platform.Application.Models.Performance;

namespace SpocOrbit.Platform.Application.Commands.ExplainPerformanceRecommendation;

public class ExplainPerformanceRecommendationRequestValidator : AbstractValidator<ExplainPerformanceRecommendationRequest>
{
    public ExplainPerformanceRecommendationRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.Id).NotEmpty();
    }
}
