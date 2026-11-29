using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.StructuredData;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.ListStructuredDataPages;

public class ListStructuredDataPagesHandler : IRequestHandler<ListStructuredDataPagesRequest, ApiResponse<PagedResult<StructuredDataPageDto>>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public ListStructuredDataPagesHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<PagedResult<StructuredDataPageDto>>> Handle(ListStructuredDataPagesRequest request, CancellationToken cancellationToken)
    {
        var filter = new StructuredDataPageFilter(request.Search, request.SchemaType, request.ParsingStatus, request.ValidationStatus, request.SortBy,
            StructuredDataValidation.IsDescending(request.SortDirection));
        var result = await _serviceContainer.StructuredDataService
            .ListPagesAsync(_currentUser.OrganizationId, request.WebsiteId, request.AuditId, filter, request.Page, request.PageSize, cancellationToken).ConfigureAwait(false);
        return ApiResponse<PagedResult<StructuredDataPageDto>>.Ok(result);
    }
}
