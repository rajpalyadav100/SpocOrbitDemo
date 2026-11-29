using FluentValidation;
using SpocOrbit.Platform.Application.Cms;

namespace SpocOrbit.Platform.Application.Commands.DisconnectCmsConnection;

public class DisconnectCmsConnectionRequestValidator : AbstractValidator<DisconnectCmsConnectionRequest>
{
    public DisconnectCmsConnectionRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.ConnectionId).NotEmpty();
    }
}
