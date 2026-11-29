using FluentValidation;

namespace SpocOrbit.Platform.Application.Commands.RunLinksImagesAnalysis;

public class RunLinksImagesAnalysisRequestValidator : AbstractValidator<RunLinksImagesAnalysisRequest>
{
    public RunLinksImagesAnalysisRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.AuditId).NotEmpty();
    }
}
