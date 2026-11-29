using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Metadata;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.ListMetadataRecommendations;

public class ListMetadataRecommendationsHandler : IRequestHandler<ListMetadataRecommendationsRequest, ApiResponse<IReadOnlyList<MetadataRecommendationDto>>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public ListMetadataRecommendationsHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<IReadOnlyList<MetadataRecommendationDto>>> Handle(ListMetadataRecommendationsRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.MetadataAnalysisService
            .ListRecommendationsAsync(_currentUser.OrganizationId, request.WebsiteId, request.AuditId, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<IReadOnlyList<MetadataRecommendationDto>>.Ok(result);
    }
}
