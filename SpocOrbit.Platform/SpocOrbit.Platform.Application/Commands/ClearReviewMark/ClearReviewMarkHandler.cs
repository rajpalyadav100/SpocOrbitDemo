using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;
using MediatR;

namespace SpocOrbit.Platform.Application.Commands.ClearReviewMark;

public class ClearReviewMarkHandler : IRequestHandler<ClearReviewMarkRequest, ApiResponse<bool>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public ClearReviewMarkHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<bool>> Handle(ClearReviewMarkRequest request, CancellationToken cancellationToken)
    {
        await _serviceContainer.FixCenterService
            .ClearReviewMarkAsync(_currentUser.OrganizationId, _currentUser.UserId, request.Source, request.FindingId, request.IfMatch,
                cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<bool>.Ok(true);
    }
}
