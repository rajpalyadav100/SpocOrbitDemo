using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Cms;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Commands.RollbackCmsChange;

public class RollbackCmsChangeHandler : IRequestHandler<RollbackCmsChangeRequest, ApiResponse<CmsChangeDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public RollbackCmsChangeHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<CmsChangeDto>> Handle(RollbackCmsChangeRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.CmsChangeService.RollbackAsync(_currentUser.OrganizationId, _currentUser.UserId, new CmsRollbackInput(request.WebsiteId, request.ChangeId, request.Confirmed), cancellationToken).ConfigureAwait(false);
        return ApiResponse<CmsChangeDto>.Ok(result, "Rollback processed.");
    }
}
