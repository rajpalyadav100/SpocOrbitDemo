using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Recommendations;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Commands.DeleteRecommendation;

public class DeleteRecommendationHandler : IRequestHandler<DeleteRecommendationRequest, ApiResponse<object?>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public DeleteRecommendationHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<object?>> Handle(DeleteRecommendationRequest request, CancellationToken cancellationToken)
    {
        await _serviceContainer.RecommendationService.DeleteAsync(_currentUser.OrganizationId, _currentUser.UserId, request.WebsiteId, request.Id, cancellationToken).ConfigureAwait(false);
        object? result = null;
        return ApiResponse<object?>.Ok(result, "Recommendation deleted.");
    }
}
