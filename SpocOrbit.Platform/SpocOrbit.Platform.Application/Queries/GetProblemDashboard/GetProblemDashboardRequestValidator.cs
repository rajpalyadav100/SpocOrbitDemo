using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Problems;
using FluentValidation;

namespace SpocOrbit.Platform.Application.Queries.GetProblemDashboard;

public class GetProblemDashboardRequestValidator : AbstractValidator<GetProblemDashboardRequest>
{
    public GetProblemDashboardRequestValidator()
    {
        ProblemFilterRules.Apply(this);

        RuleFor(x => x.PageSize)
            .InclusiveBetween(1, ProblemLimits.MaxPageSize)
            .WithMessage($"pageSize must be between 1 and {ProblemLimits.MaxPageSize}.");

        RuleFor(x => x.Page).GreaterThanOrEqualTo(1).WithMessage("page must be 1 or greater.");

        // Deep paging is expensive and useless to a person: past the cap the caller must narrow the filters.
        RuleFor(x => x)
            .Must(x =>
            {
                var withinCap = (long)(Math.Max(1, x.Page) - 1) * Math.Max(1, x.PageSize) <= ProblemLimits.MaxOffset;
                if (!withinCap) ProblemMetrics.RecordOffsetRejected();
                return withinCap;
            })
            .OverridePropertyName("page")
            .WithMessage($"PROBLEMS.OFFSET_TOO_LARGE: only the first {ProblemLimits.MaxOffset:N0} results can be paged. Narrow the filters to see more.");

        RuleFor(x => x.Sort)
            .Must(ProblemFilterRules.IsValidSort)
            .WithMessage("sort must use: severity, firstSeen, website, category, rule, url, occurrences, change (prefix - for descending).");
    }
}
