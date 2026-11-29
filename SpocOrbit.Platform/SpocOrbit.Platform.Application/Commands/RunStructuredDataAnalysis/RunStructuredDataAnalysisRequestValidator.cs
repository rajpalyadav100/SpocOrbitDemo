using FluentValidation;
using SpocOrbit.Platform.Application.Models.StructuredData;

namespace SpocOrbit.Platform.Application.Commands.RunStructuredDataAnalysis;

public class RunStructuredDataAnalysisRequestValidator : AbstractValidator<RunStructuredDataAnalysisRequest>
{
    public RunStructuredDataAnalysisRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.AuditId).NotEmpty();
    }
}
