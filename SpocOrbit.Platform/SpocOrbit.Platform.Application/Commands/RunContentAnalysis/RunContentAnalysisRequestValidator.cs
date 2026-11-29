using FluentValidation;

namespace SpocOrbit.Platform.Application.Commands.RunContentAnalysis;

public class RunContentAnalysisRequestValidator : AbstractValidator<RunContentAnalysisRequest>
{
    public RunContentAnalysisRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.AuditId).NotEmpty();
    }
}
