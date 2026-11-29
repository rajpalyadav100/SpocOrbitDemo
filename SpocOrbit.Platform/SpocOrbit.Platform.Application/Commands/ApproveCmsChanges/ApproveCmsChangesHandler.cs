using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Cms;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Commands.ApproveCmsChanges;

public class ApproveCmsChangesHandler : IRequestHandler<ApproveCmsChangesRequest, ApiResponse<CmsApprovalDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public ApproveCmsChangesHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<CmsApprovalDto>> Handle(ApproveCmsChangesRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.CmsChangeService.ApproveAsync(_currentUser.OrganizationId, _currentUser.UserId, new CmsApproveInput(request.WebsiteId, request.Items, request.Confirmed), cancellationToken).ConfigureAwait(false);
        return ApiResponse<CmsApprovalDto>.Ok(result, "Changes approved.");
    }
}
