using FluentValidation;

namespace SpocOrbit.Platform.Application.Commands.StartPageFactsExtraction;

public class StartPageFactsExtractionRequestValidator : AbstractValidator<StartPageFactsExtractionRequest>
{
    public StartPageFactsExtractionRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.AuditId).NotEmpty();

    }
}
