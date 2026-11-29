using SpocOrbit.Platform.Application.Configuration;
using FluentValidation;

namespace SpocOrbit.Platform.Application.Queries.ListFixGroups;

public class ListFixGroupsRequestValidator : AbstractValidator<ListFixGroupsRequest>
{
    public ListFixGroupsRequestValidator()
    {
        RuleFor(x => x.PageSize).InclusiveBetween(1, ProblemLimits.MaxPageSize)
            .WithMessage($"pageSize must be between 1 and {ProblemLimits.MaxPageSize}.");
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1).WithMessage("page must be 1 or greater.");
        RuleFor(x => x)
            .Must(x => (long)(Math.Max(1, x.Page) - 1) * Math.Max(1, x.PageSize) <= ProblemLimits.MaxOffset)
            .OverridePropertyName("page")
            .WithMessage($"Only the first {ProblemLimits.MaxOffset:N0} results can be paged. Narrow the filters to see more.");
        RuleFor(x => x.Q).MaximumLength(ProblemLimits.MaxSearchLength);
    }
}
