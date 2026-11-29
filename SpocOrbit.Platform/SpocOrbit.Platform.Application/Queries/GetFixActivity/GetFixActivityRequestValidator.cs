using SpocOrbit.Platform.Application.Configuration;
using FluentValidation;

namespace SpocOrbit.Platform.Application.Queries.GetFixActivity;

public class GetFixActivityRequestValidator : AbstractValidator<GetFixActivityRequest>
{
    public GetFixActivityRequestValidator()
    {
        RuleFor(x => x.PageSize).InclusiveBetween(1, ProblemLimits.MaxPageSize)
            .WithMessage($"pageSize must be between 1 and {ProblemLimits.MaxPageSize}.");
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1).WithMessage("page must be 1 or greater.");
    }
}
