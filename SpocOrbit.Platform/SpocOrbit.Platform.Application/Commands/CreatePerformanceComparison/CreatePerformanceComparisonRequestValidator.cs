using FluentValidation;
using SpocOrbit.Platform.Application.Models.Performance;

namespace SpocOrbit.Platform.Application.Commands.CreatePerformanceComparison;

public class CreatePerformanceComparisonRequestValidator : AbstractValidator<CreatePerformanceComparisonRequest>
{
    public CreatePerformanceComparisonRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.PageId).NotEmpty();
        RuleFor(x => x.ReauditId).NotEmpty();
    }
}
