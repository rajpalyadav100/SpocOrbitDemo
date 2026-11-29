using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Keywords;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Commands.RunCannibalizationAnalysis;

public class RunCannibalizationAnalysisHandler : IRequestHandler<RunCannibalizationAnalysisRequest, ApiResponse<CannibalizationRunResultDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public RunCannibalizationAnalysisHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<CannibalizationRunResultDto>> Handle(RunCannibalizationAnalysisRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.CannibalizationService
            .RunAsync(_currentUser.OrganizationId, _currentUser.UserId, request.WebsiteId, request.AuditId, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<CannibalizationRunResultDto>.Ok(result);
    }
}
