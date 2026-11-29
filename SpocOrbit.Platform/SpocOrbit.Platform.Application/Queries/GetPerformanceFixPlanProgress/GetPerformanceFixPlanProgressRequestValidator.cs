using FluentValidation;
using SpocOrbit.Platform.Application.Models.Performance;

namespace SpocOrbit.Platform.Application.Queries.GetPerformanceFixPlanProgress;

public class GetPerformanceFixPlanProgressRequestValidator : AbstractValidator<GetPerformanceFixPlanProgressRequest>
{
    public GetPerformanceFixPlanProgressRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.PlanId).NotEmpty();
    }
}
