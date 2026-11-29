using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Keywords;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.ListKeywordMappingHistory;

public class ListKeywordMappingHistoryHandler : IRequestHandler<ListKeywordMappingHistoryRequest, ApiResponse<PagedResult<KeywordMappingHistoryDto>>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public ListKeywordMappingHistoryHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<PagedResult<KeywordMappingHistoryDto>>> Handle(ListKeywordMappingHistoryRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.KeywordMappingService
            .ListHistoryAsync(_currentUser.OrganizationId, request.WebsiteId, request.PageUrl, request.Page, request.PageSize, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<PagedResult<KeywordMappingHistoryDto>>.Ok(result);
    }
}
