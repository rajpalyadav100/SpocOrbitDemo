using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Performance;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.GetPerformancePage;

public class GetPerformancePageHandler : IRequestHandler<GetPerformancePageRequest, ApiResponse<PerformancePageDetailDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GetPerformancePageHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<PerformancePageDetailDto>> Handle(GetPerformancePageRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.PerformanceService.GetPageAsync(_currentUser.OrganizationId, request.WebsiteId, request.PageId, request.AuditId, cancellationToken).ConfigureAwait(false);
        return ApiResponse<PerformancePageDetailDto>.Ok(result);
    }
}
