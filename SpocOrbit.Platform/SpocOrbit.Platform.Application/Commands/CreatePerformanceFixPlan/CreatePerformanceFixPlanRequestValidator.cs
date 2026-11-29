using FluentValidation;
using SpocOrbit.Platform.Application.Models.Performance;

namespace SpocOrbit.Platform.Application.Commands.CreatePerformanceFixPlan;

public class CreatePerformanceFixPlanRequestValidator : AbstractValidator<CreatePerformanceFixPlanRequest>
{
    public CreatePerformanceFixPlanRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.PageId).NotEmpty();
        RuleFor(x => x.Title).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Description).MaximumLength(2000);
        RuleFor(x => x.TargetScore).InclusiveBetween(0m, 100m).When(x => x.TargetScore.HasValue);
        RuleFor(x => x.RecommendationIds).Must(ids => ids is null || ids.Count <= 50).WithMessage("At most 50 recommendations can be added when creating a plan.");
        RuleForEach(x => x.RecommendationIds).NotEmpty();
    }
}
