using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Cms;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Commands.ApplyCmsChanges;

public class ApplyCmsChangesHandler : IRequestHandler<ApplyCmsChangesRequest, ApiResponse<CmsApplyResultDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public ApplyCmsChangesHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<CmsApplyResultDto>> Handle(ApplyCmsChangesRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.CmsChangeService.ApplyAsync(_currentUser.OrganizationId, _currentUser.UserId, new CmsApplyInput(request.WebsiteId, request.ApprovalId, request.ChangeIds, request.IdempotencyKey), cancellationToken).ConfigureAwait(false);
        return ApiResponse<CmsApplyResultDto>.Ok(result, "Publishing queued.");
    }
}
