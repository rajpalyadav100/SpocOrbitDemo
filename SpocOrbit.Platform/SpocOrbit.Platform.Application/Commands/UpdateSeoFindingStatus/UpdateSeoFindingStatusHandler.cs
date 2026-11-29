using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Seo;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;
using SpocOrbit.Platform.Domain.Enum;
using MediatR;

namespace SpocOrbit.Platform.Application.Commands.UpdateSeoFindingStatus;

public class UpdateSeoFindingStatusHandler : IRequestHandler<UpdateSeoFindingStatusRequest, ApiResponse<SeoFindingDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public UpdateSeoFindingStatusHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<SeoFindingDto>> Handle(UpdateSeoFindingStatusRequest request, CancellationToken cancellationToken)
    {
        // BE-FIX-002: Resolved only comes from a passed verification; record the attempt and answer 409.
        if (string.Equals(request.Status, nameof(FindingStatus.Resolved), StringComparison.OrdinalIgnoreCase))
            await _serviceContainer.ProblemResolutionService
                .RejectDirectResolveAsync(_currentUser.OrganizationId, _currentUser.UserId, ProblemSource.Seo, request.FindingId, cancellationToken)
                .ConfigureAwait(false);

        var result = await _serviceContainer.SeoService
            .UpdateFindingStatusAsync(_currentUser.OrganizationId, _currentUser.UserId, request.WebsiteId, request.FindingId, request.Status, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<SeoFindingDto>.Ok(result, "Finding status updated.");
    }
}
