using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Cms;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.GetCmsChangeStatus;

public class GetCmsChangeStatusHandler : IRequestHandler<GetCmsChangeStatusRequest, ApiResponse<CmsChangeStatusDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GetCmsChangeStatusHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<CmsChangeStatusDto>> Handle(GetCmsChangeStatusRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.CmsChangeService.GetStatusAsync(_currentUser.OrganizationId, request.WebsiteId, request.ChangeId, cancellationToken).ConfigureAwait(false);
        return ApiResponse<CmsChangeStatusDto>.Ok(result);
    }
}
