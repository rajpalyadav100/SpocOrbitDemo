using FluentValidation;
using SpocOrbit.Platform.Application.Cms;

namespace SpocOrbit.Platform.Application.Queries.ListCmsConnections;

public class ListCmsConnectionsRequestValidator : AbstractValidator<ListCmsConnectionsRequest>
{
    public ListCmsConnectionsRequestValidator()
    {
        RuleFor(x => x.WebsiteId).NotEmpty();
    }
}
