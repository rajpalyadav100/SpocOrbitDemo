using FluentValidation;
using SpocOrbit.Platform.Application.Models.Performance;

namespace SpocOrbit.Platform.Application.Commands.UpdatePerformanceFixItemStatus;

public class UpdatePerformanceFixItemStatusRequestValidator : AbstractValidator<UpdatePerformanceFixItemStatusRequest>
{
    public UpdatePerformanceFixItemStatusRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.PlanId).NotEmpty();
        RuleFor(x => x.ItemId).NotEmpty();
        RuleFor(x => x.Status).NotEmpty().Must(s => PerformanceValidation.IsEmptyOrOneOf(s, PerformanceFixItemStatuses.All)).WithMessage("Status must be Pending, InProgress, Completed, Blocked or Deferred.");
        RuleFor(x => x.Notes).MaximumLength(2000);
    }
}
