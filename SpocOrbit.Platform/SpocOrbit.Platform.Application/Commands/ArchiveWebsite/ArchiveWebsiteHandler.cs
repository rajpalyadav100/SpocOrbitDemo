using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;
using MediatR;

namespace SpocOrbit.Platform.Application.Commands.ArchiveWebsite;

public class ArchiveWebsiteHandler : IRequestHandler<ArchiveWebsiteRequest, ApiResponse<object?>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public ArchiveWebsiteHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<object?>> Handle(ArchiveWebsiteRequest request, CancellationToken cancellationToken)
    {
        await _serviceContainer.WebsiteService
            .ArchiveAsync(_currentUser.OrganizationId, request.WebsiteId, cancellationToken).ConfigureAwait(false);
        return ApiResponse<object?>.Ok(null, "Website archived.");
    }
}
