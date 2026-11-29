using FluentValidation;
using SpocOrbit.Platform.Application.Models.Performance;

namespace SpocOrbit.Platform.Application.Queries.GetPerformanceFixItemGuide;

public class GetPerformanceFixItemGuideRequestValidator : AbstractValidator<GetPerformanceFixItemGuideRequest>
{
    public GetPerformanceFixItemGuideRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.PlanId).NotEmpty();
        RuleFor(x => x.ItemId).NotEmpty();
    }
}
