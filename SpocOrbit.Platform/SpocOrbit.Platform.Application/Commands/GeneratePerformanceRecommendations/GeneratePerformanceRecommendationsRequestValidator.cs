using FluentValidation;
using SpocOrbit.Platform.Application.Models.Performance;

namespace SpocOrbit.Platform.Application.Commands.GeneratePerformanceRecommendations;

public class GeneratePerformanceRecommendationsRequestValidator : AbstractValidator<GeneratePerformanceRecommendationsRequest>
{
    public GeneratePerformanceRecommendationsRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.AuditId).NotEmpty();
    }
}
