using FluentValidation;
using SpocOrbit.Platform.Application.Cms;

namespace SpocOrbit.Platform.Application.Commands.SetCmsConnectionEnabled;

public class SetCmsConnectionEnabledRequestValidator : AbstractValidator<SetCmsConnectionEnabledRequest>
{
    public SetCmsConnectionEnabledRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.ConnectionId).NotEmpty();
    }
}
