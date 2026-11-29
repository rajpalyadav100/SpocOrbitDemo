using FluentValidation;
using SpocOrbit.Platform.Application.Models.Performance;

namespace SpocOrbit.Platform.Application.Commands.UpdatePerformanceFixPlan;

public class UpdatePerformanceFixPlanRequestValidator : AbstractValidator<UpdatePerformanceFixPlanRequest>
{
    public UpdatePerformanceFixPlanRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.PlanId).NotEmpty();
        RuleFor(x => x.Title).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Description).MaximumLength(2000);
        RuleFor(x => x.TargetScore).InclusiveBetween(0m, 100m).When(x => x.TargetScore.HasValue);
        RuleFor(x => x.Status).Must(s => PerformanceValidation.IsEmptyOrOneOf(s, PerformanceFixPlanStatuses.All)).WithMessage("Status must be Active, OnHold, Completed or Archived.");
    }
}
