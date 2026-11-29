using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.PageFacts;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.GetPageFactsOverview;

public class GetPageFactsOverviewHandler : IRequestHandler<GetPageFactsOverviewRequest, ApiResponse<PageFactsOverviewDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GetPageFactsOverviewHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<PageFactsOverviewDto>> Handle(GetPageFactsOverviewRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.PageFactsService
            .GetOverviewAsync(_currentUser.OrganizationId, request.WebsiteId, request.AuditId, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<PageFactsOverviewDto>.Ok(result);
    }
}
