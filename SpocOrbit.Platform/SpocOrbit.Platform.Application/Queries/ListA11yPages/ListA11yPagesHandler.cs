using SpocOrbit.Platform.Application.Models.Accessibility;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.ListA11yPages;

public class ListA11yPagesHandler : IRequestHandler<ListA11yPagesRequest, ApiResponse<A11yScannedPagesResponse>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public ListA11yPagesHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<A11yScannedPagesResponse>> Handle(ListA11yPagesRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.AccessibilityService
            .ListScannedPagesAsync(_currentUser.OrganizationId, request.WebsiteId, request.CrawlJobId, request.Status,
                request.Page, request.PageSize, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<A11yScannedPagesResponse>.Ok(result);
    }
}
