using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Cms;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Commands.TestCmsConnection;

public class TestCmsConnectionHandler : IRequestHandler<TestCmsConnectionRequest, ApiResponse<CmsConnectionDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public TestCmsConnectionHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<CmsConnectionDto>> Handle(TestCmsConnectionRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.CmsConnectionService.TestAsync(_currentUser.OrganizationId, _currentUser.UserId, request.WebsiteId, request.ConnectionId, cancellationToken).ConfigureAwait(false);
        return ApiResponse<CmsConnectionDto>.Ok(result, "CMS connection tested.");
    }
}
