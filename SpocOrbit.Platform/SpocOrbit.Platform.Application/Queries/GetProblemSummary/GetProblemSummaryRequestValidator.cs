using SpocOrbit.Platform.Application.Problems;
using FluentValidation;

namespace SpocOrbit.Platform.Application.Queries.GetProblemSummary;

public class GetProblemSummaryRequestValidator : AbstractValidator<GetProblemSummaryRequest>
{
    public GetProblemSummaryRequestValidator() => ProblemFilterRules.Apply(this);
}
