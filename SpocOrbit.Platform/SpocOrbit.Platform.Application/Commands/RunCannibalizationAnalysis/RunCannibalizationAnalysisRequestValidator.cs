using FluentValidation;

namespace SpocOrbit.Platform.Application.Commands.RunCannibalizationAnalysis;

public class RunCannibalizationAnalysisRequestValidator : AbstractValidator<RunCannibalizationAnalysisRequest>
{
    public RunCannibalizationAnalysisRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.AuditId).NotEmpty();
    }
}
