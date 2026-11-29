using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Keywords;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Commands.UpdateCannibalizationStatus;

public class UpdateCannibalizationStatusHandler : IRequestHandler<UpdateCannibalizationStatusRequest, ApiResponse<CannibalizationStatusUpdateDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public UpdateCannibalizationStatusHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<CannibalizationStatusUpdateDto>> Handle(UpdateCannibalizationStatusRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.CannibalizationService
            .UpdateStatusAsync(_currentUser.OrganizationId, _currentUser.UserId, request.WebsiteId, request.CandidateId, request.Status, request.Notes, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<CannibalizationStatusUpdateDto>.Ok(result);
    }
}
