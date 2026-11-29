using SpocOrbit.Platform.Application.Models.Accessibility;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;
using SpocOrbit.Platform.Domain.Enum;
using MediatR;

namespace SpocOrbit.Platform.Application.Commands.UpdateA11yFindingStatus;

public class UpdateA11yFindingStatusHandler : IRequestHandler<UpdateA11yFindingStatusRequest, ApiResponse<A11yFindingDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public UpdateA11yFindingStatusHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<A11yFindingDto>> Handle(UpdateA11yFindingStatusRequest request, CancellationToken cancellationToken)
    {
        // BE-FIX-002: Resolved only comes from a passed verification; record the attempt and answer 409.
        if (request.Status == FindingStatus.Resolved)
            await _serviceContainer.ProblemResolutionService
                .RejectDirectResolveAsync(_currentUser.OrganizationId, _currentUser.UserId, ProblemSource.Accessibility, request.FindingId, cancellationToken)
                .ConfigureAwait(false);

        var result = await _serviceContainer.AccessibilityService
            .UpdateFindingStatusAsync(_currentUser.OrganizationId, request.WebsiteId, request.FindingId, request.Status, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<A11yFindingDto>.Ok(result, "Finding status updated.");
    }
}
