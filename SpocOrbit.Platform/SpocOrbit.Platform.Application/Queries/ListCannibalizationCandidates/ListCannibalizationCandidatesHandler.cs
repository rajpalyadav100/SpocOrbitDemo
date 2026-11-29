using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Keywords;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.ListCannibalizationCandidates;

public class ListCannibalizationCandidatesHandler : IRequestHandler<ListCannibalizationCandidatesRequest, ApiResponse<PagedResult<CannibalizationCandidateDto>>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public ListCannibalizationCandidatesHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<PagedResult<CannibalizationCandidateDto>>> Handle(ListCannibalizationCandidatesRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.CannibalizationService
            .ListAsync(_currentUser.OrganizationId, request.WebsiteId, new CannibalizationFilter(request.Search, request.Status, request.Intent, request.Impact, request.MinSimilarity, request.MaxSimilarity, request.AuditId, request.SortBy, string.Equals(request.SortDirection, "desc", StringComparison.OrdinalIgnoreCase)), request.Page, request.PageSize, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<PagedResult<CannibalizationCandidateDto>>.Ok(result);
    }
}
