using FluentValidation;
using SpocOrbit.Platform.Application.Models.Performance;

namespace SpocOrbit.Platform.Application.Queries.ListPerformanceComparisons;

public class ListPerformanceComparisonsRequestValidator : AbstractValidator<ListPerformanceComparisonsRequest>
{
    public ListPerformanceComparisonsRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.PageId).NotEmpty();
    }
}
