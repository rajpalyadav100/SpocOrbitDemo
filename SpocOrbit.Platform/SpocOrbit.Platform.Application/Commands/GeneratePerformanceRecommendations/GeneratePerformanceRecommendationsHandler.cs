using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Performance;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Commands.GeneratePerformanceRecommendations;

public class GeneratePerformanceRecommendationsHandler : IRequestHandler<GeneratePerformanceRecommendationsRequest, ApiResponse<PerformanceGenerateResultDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GeneratePerformanceRecommendationsHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<PerformanceGenerateResultDto>> Handle(GeneratePerformanceRecommendationsRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.PerformanceService.GenerateRecommendationsAsync(_currentUser.OrganizationId, request.WebsiteId, request.AuditId, request.PageId, cancellationToken).ConfigureAwait(false);
        return ApiResponse<PerformanceGenerateResultDto>.Ok(result);
    }
}
