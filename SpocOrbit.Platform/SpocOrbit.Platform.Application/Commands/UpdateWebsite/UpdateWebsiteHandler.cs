using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Websites;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;
using MediatR;

namespace SpocOrbit.Platform.Application.Commands.UpdateWebsite;

public class UpdateWebsiteHandler : IRequestHandler<UpdateWebsiteRequest, ApiResponse<WebsiteSummary>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public UpdateWebsiteHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<WebsiteSummary>> Handle(UpdateWebsiteRequest request, CancellationToken cancellationToken)
    {
        var website = await _serviceContainer.WebsiteService
            .UpdateAsync(_currentUser.OrganizationId, request.WebsiteId,
                new UpdateWebsiteInput(request.Name, request.Url, request.Status, request.RenderMode), cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<WebsiteSummary>.Ok(website, "Website updated.");
    }
}
