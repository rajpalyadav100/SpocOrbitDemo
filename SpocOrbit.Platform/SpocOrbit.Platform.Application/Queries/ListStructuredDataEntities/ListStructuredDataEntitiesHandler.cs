using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.StructuredData;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.ListStructuredDataEntities;

public class ListStructuredDataEntitiesHandler : IRequestHandler<ListStructuredDataEntitiesRequest, ApiResponse<PagedResult<StructuredDataEntityDto>>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public ListStructuredDataEntitiesHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<PagedResult<StructuredDataEntityDto>>> Handle(ListStructuredDataEntitiesRequest request, CancellationToken cancellationToken)
    {
        var filter = new StructuredDataEntityFilter(request.Search, request.SchemaType, request.Format, request.ParsingStatus, request.ValidationStatus, request.SortBy,
            StructuredDataValidation.IsDescending(request.SortDirection));
        var result = await _serviceContainer.StructuredDataService
            .ListEntitiesAsync(_currentUser.OrganizationId, request.WebsiteId, request.AuditId, filter, request.Page, request.PageSize, cancellationToken).ConfigureAwait(false);
        return ApiResponse<PagedResult<StructuredDataEntityDto>>.Ok(result);
    }
}
