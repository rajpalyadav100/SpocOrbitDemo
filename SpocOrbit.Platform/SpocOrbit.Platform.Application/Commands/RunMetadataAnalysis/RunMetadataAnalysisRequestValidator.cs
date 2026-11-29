using FluentValidation;

namespace SpocOrbit.Platform.Application.Commands.RunMetadataAnalysis;

public class RunMetadataAnalysisRequestValidator : AbstractValidator<RunMetadataAnalysisRequest>
{
    public RunMetadataAnalysisRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.AuditId).NotEmpty();
    }
}
