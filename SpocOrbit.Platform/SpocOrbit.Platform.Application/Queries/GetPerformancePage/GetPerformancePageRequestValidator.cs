using FluentValidation;
using SpocOrbit.Platform.Application.Models.Performance;

namespace SpocOrbit.Platform.Application.Queries.GetPerformancePage;

public class GetPerformancePageRequestValidator : AbstractValidator<GetPerformancePageRequest>
{
    public GetPerformancePageRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.PageId).NotEmpty();
    }
}
