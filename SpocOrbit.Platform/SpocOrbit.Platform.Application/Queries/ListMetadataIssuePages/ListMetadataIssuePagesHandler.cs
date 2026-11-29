using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Metadata;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.ListMetadataIssuePages;

public class ListMetadataIssuePagesHandler : IRequestHandler<ListMetadataIssuePagesRequest, ApiResponse<PagedResult<MetadataAffectedPageDto>>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public ListMetadataIssuePagesHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<PagedResult<MetadataAffectedPageDto>>> Handle(ListMetadataIssuePagesRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.MetadataAnalysisService
            .ListIssuePagesAsync(_currentUser.OrganizationId, request.WebsiteId, request.AuditId, request.IssueId, request.Search, request.Indexability,
                request.Page, request.PageSize, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<PagedResult<MetadataAffectedPageDto>>.Ok(result);
    }
}
