using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Technical;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.GetTechnicalTrends;

public class GetTechnicalTrendsHandler : IRequestHandler<GetTechnicalTrendsRequest, ApiResponse<IReadOnlyList<TechnicalTrendPointDto>>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GetTechnicalTrendsHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<IReadOnlyList<TechnicalTrendPointDto>>> Handle(GetTechnicalTrendsRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.TechnicalSeoService
            .GetTrendsAsync(_currentUser.OrganizationId, request.WebsiteId, request.Take, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<IReadOnlyList<TechnicalTrendPointDto>>.Ok(result);
    }
}
