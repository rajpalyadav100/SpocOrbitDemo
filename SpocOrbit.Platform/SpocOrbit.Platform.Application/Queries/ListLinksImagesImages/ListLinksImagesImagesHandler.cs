using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.LinksImages;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.ListLinksImagesImages;

public class ListLinksImagesImagesHandler : IRequestHandler<ListLinksImagesImagesRequest, ApiResponse<PagedResult<LinksImagesImageDto>>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public ListLinksImagesImagesHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<PagedResult<LinksImagesImageDto>>> Handle(ListLinksImagesImagesRequest request, CancellationToken cancellationToken)
    {
        var filter = new LinksImagesImageFilter(request.Search, request.AltStatus, request.Format, request.MinBytes, request.MaxBytes, request.ValidationStatus,
            request.Issue, request.SortBy, LinksImagesValidation.IsDescending(request.SortDirection));
        var result = await _serviceContainer.LinksImagesService
            .ListImagesAsync(_currentUser.OrganizationId, request.WebsiteId, request.AuditId, filter, request.Page, request.PageSize, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<PagedResult<LinksImagesImageDto>>.Ok(result);
    }
}
