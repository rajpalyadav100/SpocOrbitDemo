using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.LinksImages;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.ListLinksImagesInternalLinks;

public class ListLinksImagesInternalLinksHandler : IRequestHandler<ListLinksImagesInternalLinksRequest, ApiResponse<PagedResult<LinksImagesLinkDto>>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public ListLinksImagesInternalLinksHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<PagedResult<LinksImagesLinkDto>>> Handle(ListLinksImagesInternalLinksRequest request, CancellationToken cancellationToken)
    {
        var filter = new LinksImagesLinkFilter(request.Search, request.LinkType, request.Status, request.Redirecting, request.SortBy,
            LinksImagesValidation.IsDescending(request.SortDirection));
        var result = await _serviceContainer.LinksImagesService
            .ListInternalLinksAsync(_currentUser.OrganizationId, request.WebsiteId, request.AuditId, filter, request.Page, request.PageSize, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<PagedResult<LinksImagesLinkDto>>.Ok(result);
    }
}
