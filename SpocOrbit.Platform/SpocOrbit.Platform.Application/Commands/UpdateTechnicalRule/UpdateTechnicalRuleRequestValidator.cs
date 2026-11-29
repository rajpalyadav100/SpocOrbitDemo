using FluentValidation;

namespace SpocOrbit.Platform.Application.Commands.UpdateTechnicalRule;

public class UpdateTechnicalRuleRequestValidator : AbstractValidator<UpdateTechnicalRuleRequest>
{
    public UpdateTechnicalRuleRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.RuleCode).NotEmpty().Matches(@"^(?i)TECH-\d{3}$").WithMessage("Rule codes look like TECH-001.");
        RuleFor(x => x.Severity).Must(v => v is null || new[] { "Error", "Warning", "Info" }.Contains(v, StringComparer.OrdinalIgnoreCase))
            .WithMessage("Severity must be Error, Warning or Info.");
    }
}
