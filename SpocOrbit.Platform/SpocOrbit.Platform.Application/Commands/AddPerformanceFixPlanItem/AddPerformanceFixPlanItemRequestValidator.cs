using FluentValidation;
using SpocOrbit.Platform.Application.Models.Performance;

namespace SpocOrbit.Platform.Application.Commands.AddPerformanceFixPlanItem;

public class AddPerformanceFixPlanItemRequestValidator : AbstractValidator<AddPerformanceFixPlanItemRequest>
{
    public AddPerformanceFixPlanItemRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.PlanId).NotEmpty();
        RuleFor(x => x).Must(x => x.RecommendationId.HasValue || !string.IsNullOrWhiteSpace(x.Title)).WithMessage("Provide a recommendation or a title.");
        RuleFor(x => x.Title).MaximumLength(300);
        RuleFor(x => x.Description).MaximumLength(2000);
        RuleFor(x => x.Instructions).MaximumLength(2000);
        RuleFor(x => x.Notes).MaximumLength(2000);
        RuleFor(x => x.MetricCode).Must(PerformanceValidation.IsMetric).WithMessage("Unknown metric.");
        RuleFor(x => x.Priority).Must(p => PerformanceValidation.IsEmptyOrOneOf(p, PerformanceValidation.Priorities)).WithMessage("Priority must be Low, Medium or High.");
        RuleFor(x => x.Effort).Must(e => PerformanceValidation.IsEmptyOrOneOf(e, PerformanceValidation.Priorities)).WithMessage("Effort must be Low, Medium or High.");
    }
}
