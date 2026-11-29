using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Fixes;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;
using MediatR;

namespace SpocOrbit.Platform.Application.Commands.UpsertReviewMark;

public class UpsertReviewMarkHandler : IRequestHandler<UpsertReviewMarkRequest, ApiResponse<ReviewMarkResult>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public UpsertReviewMarkHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<ReviewMarkResult>> Handle(UpsertReviewMarkRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.FixCenterService
            .UpsertReviewMarkAsync(_currentUser.OrganizationId, _currentUser.UserId, request.Source, request.FindingId,
                request.Note, request.AssigneeUserId, request.IfMatch, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<ReviewMarkResult>.Ok(result);
    }
}
