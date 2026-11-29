using SpocOrbit.Platform.Application.Models.Accessibility;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.ListA11yFindings;

public class ListA11yFindingsHandler : IRequestHandler<ListA11yFindingsRequest, ApiResponse<A11yFindingsResponse>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public ListA11yFindingsHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<A11yFindingsResponse>> Handle(ListA11yFindingsRequest request, CancellationToken cancellationToken)
    {
        var filter = new A11yFindingFilter(request.CrawlJobId, request.Severity, request.Status, request.NeedsManualReview,
            request.ReviewType, request.RuleCode, request.Url, request.WcagLevel, request.Principle, request.Sort);

        var result = await _serviceContainer.AccessibilityService
            .ListFindingsAsync(_currentUser.OrganizationId, request.WebsiteId, filter, request.Page, request.PageSize, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<A11yFindingsResponse>.Ok(result);
    }
}
