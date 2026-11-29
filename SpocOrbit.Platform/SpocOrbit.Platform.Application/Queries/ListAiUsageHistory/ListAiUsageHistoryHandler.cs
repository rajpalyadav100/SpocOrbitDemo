using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Recommendations;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.ListAiUsageHistory;

public class ListAiUsageHistoryHandler : IRequestHandler<ListAiUsageHistoryRequest, ApiResponse<PagedResult<AiUsageHistoryItemDto>>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public ListAiUsageHistoryHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<PagedResult<AiUsageHistoryItemDto>>> Handle(ListAiUsageHistoryRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.RecommendationAiService.ListUsageHistoryAsync(_currentUser.OrganizationId, request.WebsiteId, request.DateFrom, request.DateTo, request.PageNumber, request.PageSize, cancellationToken).ConfigureAwait(false);
        return ApiResponse<PagedResult<AiUsageHistoryItemDto>>.Ok(result);
    }
}
