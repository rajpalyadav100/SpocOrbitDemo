using FluentValidation;

namespace SpocOrbit.Platform.Application.Commands.CreateWebsite;

public class CreateWebsiteRequestValidator : AbstractValidator<CreateWebsiteRequest>
{
    public CreateWebsiteRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().WithMessage("Website name is required.").MaximumLength(200);
        RuleFor(x => x.Url).NotEmpty().WithMessage("Website URL is required.").MaximumLength(2048);
    }
}
