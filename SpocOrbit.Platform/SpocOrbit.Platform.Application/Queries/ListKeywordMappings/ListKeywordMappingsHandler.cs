using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Keywords;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.ListKeywordMappings;

public class ListKeywordMappingsHandler : IRequestHandler<ListKeywordMappingsRequest, ApiResponse<PagedResult<KeywordPageMappingDto>>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public ListKeywordMappingsHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<PagedResult<KeywordPageMappingDto>>> Handle(ListKeywordMappingsRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.KeywordMappingService
            .ListAsync(_currentUser.OrganizationId, request.WebsiteId, new KeywordMappingFilter(request.Search, request.Status, request.Intent), request.Page, request.PageSize, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<PagedResult<KeywordPageMappingDto>>.Ok(result);
    }
}
