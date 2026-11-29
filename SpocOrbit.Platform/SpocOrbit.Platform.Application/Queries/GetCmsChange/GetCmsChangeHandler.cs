using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Cms;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.GetCmsChange;

public class GetCmsChangeHandler : IRequestHandler<GetCmsChangeRequest, ApiResponse<CmsChangeDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GetCmsChangeHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<CmsChangeDto>> Handle(GetCmsChangeRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.CmsChangeService.GetAsync(_currentUser.OrganizationId, request.WebsiteId, request.ChangeId, cancellationToken).ConfigureAwait(false);
        return ApiResponse<CmsChangeDto>.Ok(result);
    }
}
