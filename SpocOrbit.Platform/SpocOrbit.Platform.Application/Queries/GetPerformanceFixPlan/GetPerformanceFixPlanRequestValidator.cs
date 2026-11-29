using FluentValidation;
using SpocOrbit.Platform.Application.Models.Performance;

namespace SpocOrbit.Platform.Application.Queries.GetPerformanceFixPlan;

public class GetPerformanceFixPlanRequestValidator : AbstractValidator<GetPerformanceFixPlanRequest>
{
    public GetPerformanceFixPlanRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.PlanId).NotEmpty();
    }
}
