using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Recommendations;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Application.Seo.Recommendations;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.GetRecommendationSettings;

public class GetRecommendationSettingsHandler : IRequestHandler<GetRecommendationSettingsRequest, ApiResponse<RecSettingsDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GetRecommendationSettingsHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<RecSettingsDto>> Handle(GetRecommendationSettingsRequest request, CancellationToken cancellationToken)
    {
        var settings = await _serviceContainer.RecommendationSettingsService.GetAsync(_currentUser.OrganizationId, request.WebsiteId, cancellationToken).ConfigureAwait(false);
        var result = settings with { CanEdit = RecommendationContract.IsAdmin(_currentUser.Roles) };
        return ApiResponse<RecSettingsDto>.Ok(result);
    }
}
