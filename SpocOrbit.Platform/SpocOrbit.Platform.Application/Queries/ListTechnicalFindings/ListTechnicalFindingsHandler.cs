using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Technical;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.ListTechnicalFindings;

public class ListTechnicalFindingsHandler : IRequestHandler<ListTechnicalFindingsRequest, ApiResponse<PagedResult<TechnicalFindingDto>>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public ListTechnicalFindingsHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<PagedResult<TechnicalFindingDto>>> Handle(ListTechnicalFindingsRequest request, CancellationToken cancellationToken)
    {
        var filter = new TechnicalFindingFilter(request.Search, request.Severity, request.Category, request.Status, request.RuleCode,
            request.SortBy, (request.SortDirection ?? "asc").StartsWith("desc", StringComparison.OrdinalIgnoreCase));
        var result = await _serviceContainer.TechnicalSeoService
            .ListFindingsAsync(_currentUser.OrganizationId, request.WebsiteId, request.CrawlJobId, filter, request.Page, request.PageSize, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<PagedResult<TechnicalFindingDto>>.Ok(result);
    }
}
