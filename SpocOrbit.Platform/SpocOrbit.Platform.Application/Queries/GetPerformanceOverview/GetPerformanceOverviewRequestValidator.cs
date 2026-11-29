using FluentValidation;
using SpocOrbit.Platform.Application.Models.Performance;

namespace SpocOrbit.Platform.Application.Queries.GetPerformanceOverview;

public class GetPerformanceOverviewRequestValidator : AbstractValidator<GetPerformanceOverviewRequest>
{
    public GetPerformanceOverviewRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
    }
}
