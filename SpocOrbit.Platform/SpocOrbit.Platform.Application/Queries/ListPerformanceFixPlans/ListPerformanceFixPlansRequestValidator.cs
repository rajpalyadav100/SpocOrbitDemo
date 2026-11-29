using FluentValidation;
using SpocOrbit.Platform.Application.Models.Performance;

namespace SpocOrbit.Platform.Application.Queries.ListPerformanceFixPlans;

public class ListPerformanceFixPlansRequestValidator : AbstractValidator<ListPerformanceFixPlansRequest>
{
    public ListPerformanceFixPlansRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.Status).Must(s => PerformanceValidation.IsEmptyOrOneOf(s, PerformanceFixPlanStatuses.All)).WithMessage("Status must be Active, OnHold, Completed or Archived.");
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
    }
}
