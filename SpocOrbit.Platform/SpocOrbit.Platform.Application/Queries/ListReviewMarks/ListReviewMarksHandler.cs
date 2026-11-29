using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Fixes;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.ListReviewMarks;

public class ListReviewMarksHandler : IRequestHandler<ListReviewMarksRequest, ApiResponse<PagedResult<ReviewMarkListItemDto>>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public ListReviewMarksHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<PagedResult<ReviewMarkListItemDto>>> Handle(ListReviewMarksRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.FixCenterService
            .ListReviewMarksAsync(_currentUser.OrganizationId, _currentUser.UserId, request.WebsiteId, request.Assignee, request.State,
                request.Page, request.PageSize, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<PagedResult<ReviewMarkListItemDto>>.Ok(result);
    }
}
