using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.PageFacts;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.GetPageFacts;

public class GetPageFactsHandler : IRequestHandler<GetPageFactsRequest, ApiResponse<PageFactDetailDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GetPageFactsHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<PageFactDetailDto>> Handle(GetPageFactsRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.PageFactsService
            .GetAsync(_currentUser.OrganizationId, request.WebsiteId, request.AuditId, request.CrawlPageId, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<PageFactDetailDto>.Ok(result);
    }
}
