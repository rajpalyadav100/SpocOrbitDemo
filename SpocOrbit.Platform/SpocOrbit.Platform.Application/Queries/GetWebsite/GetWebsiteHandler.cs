using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Websites;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.GetWebsite;

public class GetWebsiteHandler : IRequestHandler<GetWebsiteRequest, ApiResponse<WebsiteSummary>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GetWebsiteHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<WebsiteSummary>> Handle(GetWebsiteRequest request, CancellationToken cancellationToken)
    {
        var website = await _serviceContainer.WebsiteService
            .GetAsync(_currentUser.OrganizationId, request.WebsiteId, cancellationToken).ConfigureAwait(false);
        return ApiResponse<WebsiteSummary>.Ok(website);
    }
}
