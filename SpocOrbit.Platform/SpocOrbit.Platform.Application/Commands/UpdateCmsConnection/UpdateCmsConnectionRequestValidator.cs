using FluentValidation;
using SpocOrbit.Platform.Application.Cms;

namespace SpocOrbit.Platform.Application.Commands.UpdateCmsConnection;

public class UpdateCmsConnectionRequestValidator : AbstractValidator<UpdateCmsConnectionRequest>
{
    public UpdateCmsConnectionRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.ConnectionId).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(CmsRules.MaxNameLength);
        RuleFor(x => x.SiteIdentifier).NotEmpty().MaximumLength(2048);
    }
}
