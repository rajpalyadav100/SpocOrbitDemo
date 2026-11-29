using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.ListTechnicalPageAnalysis;

public class ListTechnicalPageAnalysisHandler : IRequestHandler<ListTechnicalPageAnalysisRequest, ApiResponse<PagedResult<object>>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public ListTechnicalPageAnalysisHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<PagedResult<object>>> Handle(ListTechnicalPageAnalysisRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.TechnicalSeoService
            .ListPageAnalysisAsync(_currentUser.OrganizationId, request.WebsiteId, request.CrawlJobId, request.Kind, request.Search, request.Status,
                (request.SortDirection ?? "asc").StartsWith("desc", StringComparison.OrdinalIgnoreCase), request.Page, request.PageSize, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<PagedResult<object>>.Ok(result);
    }
}
