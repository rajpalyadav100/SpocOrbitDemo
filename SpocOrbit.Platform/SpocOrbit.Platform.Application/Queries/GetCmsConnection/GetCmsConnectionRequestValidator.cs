using FluentValidation;
using SpocOrbit.Platform.Application.Cms;

namespace SpocOrbit.Platform.Application.Queries.GetCmsConnection;

public class GetCmsConnectionRequestValidator : AbstractValidator<GetCmsConnectionRequest>
{
    public GetCmsConnectionRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
        RuleFor(x => x.ConnectionId).NotEmpty();
    }
}
