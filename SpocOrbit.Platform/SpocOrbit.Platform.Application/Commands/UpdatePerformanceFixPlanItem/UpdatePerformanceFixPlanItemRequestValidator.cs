using FluentValidation;
using SpocOrbit.Platform.Application.Models.Performance;

namespace SpocOrbit.Platform.Application.Commands.UpdatePerformanceFixPlanItem;

public class UpdatePerformanceFixPlanItemRequestValidator : AbstractValidator<UpdatePerformanceFixPlanItemRequest>
{
    public UpdatePerformanceFixPlanItemRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.PlanId).NotEmpty();
        RuleFor(x => x.ItemId).NotEmpty();
        RuleFor(x => x.Title).NotEmpty().MaximumLength(300);
        RuleFor(x => x.Description).MaximumLength(2000);
        RuleFor(x => x.Instructions).MaximumLength(2000);
        RuleFor(x => x.Notes).MaximumLength(2000);
        RuleFor(x => x.Priority).Must(p => PerformanceValidation.IsEmptyOrOneOf(p, PerformanceValidation.Priorities)).WithMessage("Priority must be Low, Medium or High.");
        RuleFor(x => x.Effort).Must(e => PerformanceValidation.IsEmptyOrOneOf(e, PerformanceValidation.Priorities)).WithMessage("Effort must be Low, Medium or High.");
    }
}
