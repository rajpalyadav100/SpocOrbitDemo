using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Recommendations;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.GetRecommendationOverview;

public class GetRecommendationOverviewHandler : IRequestHandler<GetRecommendationOverviewRequest, ApiResponse<RecommendationOverviewDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GetRecommendationOverviewHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<RecommendationOverviewDto>> Handle(GetRecommendationOverviewRequest request, CancellationToken cancellationToken)
    {
        var overview = await _serviceContainer.RecommendationService.GetOverviewAsync(_currentUser.OrganizationId, request.WebsiteId, request.AuditId, cancellationToken).ConfigureAwait(false);
        var settings = await _serviceContainer.RecommendationSettingsService.GetAsync(_currentUser.OrganizationId, request.WebsiteId, cancellationToken).ConfigureAwait(false);
        var usage = settings.ShowAiUsage ? await _serviceContainer.RecommendationAiService.GetUsageAsync(_currentUser.OrganizationId, request.WebsiteId, cancellationToken).ConfigureAwait(false) : null;
        var result = overview with { AiUsage = usage };
        return ApiResponse<RecommendationOverviewDto>.Ok(result);
    }
}
