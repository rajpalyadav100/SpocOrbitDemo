using FluentValidation;
using SpocOrbit.Platform.Application.Cms;

namespace SpocOrbit.Platform.Application.Commands.CreateCmsConnection;

public class CreateCmsConnectionRequestValidator : AbstractValidator<CreateCmsConnectionRequest>
{
    public CreateCmsConnectionRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.Provider).NotEmpty().MaximumLength(40);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(CmsRules.MaxNameLength);
        RuleFor(x => x.SiteIdentifier).NotEmpty().MaximumLength(2048);
        RuleFor(x => x.CredentialRef).NotEmpty().MaximumLength(100);
    }
}
