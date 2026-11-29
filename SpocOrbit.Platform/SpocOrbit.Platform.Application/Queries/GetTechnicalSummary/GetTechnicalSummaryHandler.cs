using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Technical;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.GetTechnicalSummary;

public class GetTechnicalSummaryHandler : IRequestHandler<GetTechnicalSummaryRequest, ApiResponse<TechnicalSummaryDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GetTechnicalSummaryHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<TechnicalSummaryDto>> Handle(GetTechnicalSummaryRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.TechnicalSeoService
            .GetSummaryAsync(_currentUser.OrganizationId, request.WebsiteId, request.CrawlJobId, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<TechnicalSummaryDto>.Ok(result);
    }
}
