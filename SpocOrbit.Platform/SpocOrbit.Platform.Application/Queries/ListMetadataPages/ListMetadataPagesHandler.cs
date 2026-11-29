using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Metadata;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.ListMetadataPages;

public class ListMetadataPagesHandler : IRequestHandler<ListMetadataPagesRequest, ApiResponse<PagedResult<MetadataPageDto>>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public ListMetadataPagesHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<PagedResult<MetadataPageDto>>> Handle(ListMetadataPagesRequest request, CancellationToken cancellationToken)
    {
        var filter = new MetadataPageFilter(request.Search, request.Status, request.Indexability, request.IssueCategory, request.ContentType,
            request.SortBy, (request.SortDirection ?? "asc").StartsWith("desc", StringComparison.OrdinalIgnoreCase));
        var result = await _serviceContainer.MetadataAnalysisService
            .ListPagesAsync(_currentUser.OrganizationId, request.WebsiteId, request.AuditId, filter, request.Page, request.PageSize, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<PagedResult<MetadataPageDto>>.Ok(result);
    }
}
