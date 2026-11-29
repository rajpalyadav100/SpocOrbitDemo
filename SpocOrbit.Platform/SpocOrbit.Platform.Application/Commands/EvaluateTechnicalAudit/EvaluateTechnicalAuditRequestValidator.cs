using FluentValidation;

namespace SpocOrbit.Platform.Application.Commands.EvaluateTechnicalAudit;

public class EvaluateTechnicalAuditRequestValidator : AbstractValidator<EvaluateTechnicalAuditRequest>
{
    public EvaluateTechnicalAuditRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.CrawlJobId).NotEmpty();
        RuleFor(x => x.RuleCodes).NotNull().Must(c => c is null || c.Count <= 50).WithMessage("At most 50 rule codes can be requested.");
        RuleForEach(x => x.RuleCodes).Matches(@"^(?i)TECH-\d{3}$").WithMessage("Rule codes look like TECH-001.");
    }
}
