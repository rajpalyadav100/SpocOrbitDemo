using SpocOrbit.Platform.Application.Configuration;
using FluentValidation;

namespace SpocOrbit.Platform.Application.Queries.GetFixGroup;

public class GetFixGroupRequestValidator : AbstractValidator<GetFixGroupRequest>
{
    public GetFixGroupRequestValidator()
    {
        // GAP-02: On-Page rule codes are hyphenated (LINK-001, TECH-001); same allow-list as the web app's isRuleCode.
        RuleFor(x => x.RuleCode).NotEmpty().MaximumLength(100).Matches("^[A-Za-z0-9_.-]+$")
            .WithMessage("ruleCode must contain only letters, digits, dots, hyphens and underscores.");
        RuleFor(x => x.PageSize).InclusiveBetween(1, ProblemLimits.MaxPageSize)
            .WithMessage($"pageSize must be between 1 and {ProblemLimits.MaxPageSize}.");
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1).WithMessage("page must be 1 or greater.");
        RuleFor(x => x)
            .Must(x => (long)(Math.Max(1, x.Page) - 1) * Math.Max(1, x.PageSize) <= ProblemLimits.MaxOffset)
            .OverridePropertyName("page")
            .WithMessage($"Only the first {ProblemLimits.MaxOffset:N0} results can be paged. Narrow the filters to see more.");
    }
}
