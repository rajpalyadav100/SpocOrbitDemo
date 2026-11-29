using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Seo;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.GetSeoOverview;

/// <summary>DG-ON-001-BE: read-only; delegates to <c>SeoService.GetOverviewAsync</c>.</summary>
public class GetSeoOverviewHandler : IRequestHandler<GetSeoOverviewRequest, ApiResponse<SeoOverviewDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GetSeoOverviewHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<SeoOverviewDto>> Handle(GetSeoOverviewRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.SeoService
            .GetOverviewAsync(_currentUser.OrganizationId, request.WebsiteId, request.CrawlJobId, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<SeoOverviewDto>.Ok(result);
    }
}
