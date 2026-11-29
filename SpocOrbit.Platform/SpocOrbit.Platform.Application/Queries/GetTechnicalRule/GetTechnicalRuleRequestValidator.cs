using FluentValidation;

namespace SpocOrbit.Platform.Application.Queries.GetTechnicalRule;

public class GetTechnicalRuleRequestValidator : AbstractValidator<GetTechnicalRuleRequest>
{
    public GetTechnicalRuleRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.RuleCode).NotEmpty().Matches(@"^(?i)TECH-\d{3}$").WithMessage("Rule codes look like TECH-001.");
    }
}
