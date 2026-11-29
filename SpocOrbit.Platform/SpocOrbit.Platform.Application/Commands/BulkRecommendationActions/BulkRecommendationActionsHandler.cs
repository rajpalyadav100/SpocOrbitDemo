using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Recommendations;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Commands.BulkRecommendationActions;

public class BulkRecommendationActionsHandler : IRequestHandler<BulkRecommendationActionsRequest, ApiResponse<BulkRecommendationResultDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public BulkRecommendationActionsHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<BulkRecommendationResultDto>> Handle(BulkRecommendationActionsRequest request, CancellationToken cancellationToken)
    {
        var input = new BulkRecommendationInput(request.WebsiteId, request.Action, request.Ids, request.Priority, request.Status);
        var result = await _serviceContainer.RecommendationService.BulkAsync(_currentUser.OrganizationId, _currentUser.UserId, input, request.IdempotencyKey, cancellationToken).ConfigureAwait(false);
        return ApiResponse<BulkRecommendationResultDto>.Ok(result);
    }
}
