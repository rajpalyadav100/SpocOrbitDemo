using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Websites;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;
using MediatR;

namespace SpocOrbit.Platform.Application.Commands.CreateWebsite;

public class CreateWebsiteHandler : IRequestHandler<CreateWebsiteRequest, ApiResponse<WebsiteSummary>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public CreateWebsiteHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<WebsiteSummary>> Handle(CreateWebsiteRequest request, CancellationToken cancellationToken)
    {
        var website = await _serviceContainer.WebsiteService
            .CreateAsync(_currentUser.OrganizationId, new CreateWebsiteInput(request.Name, request.Url), cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<WebsiteSummary>.Ok(website, "Website added.");
    }
}
