using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.StructuredData;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Commands.RunStructuredDataAnalysis;

public class RunStructuredDataAnalysisHandler : IRequestHandler<RunStructuredDataAnalysisRequest, ApiResponse<StructuredDataRunResultDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public RunStructuredDataAnalysisHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<StructuredDataRunResultDto>> Handle(RunStructuredDataAnalysisRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.StructuredDataService
            .RunAsync(_currentUser.OrganizationId, request.WebsiteId, request.AuditId, cancellationToken).ConfigureAwait(false);
        return ApiResponse<StructuredDataRunResultDto>.Ok(result);
    }
}
