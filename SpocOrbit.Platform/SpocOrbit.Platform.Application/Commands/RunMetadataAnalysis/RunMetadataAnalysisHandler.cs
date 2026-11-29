using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Metadata;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Commands.RunMetadataAnalysis;

public class RunMetadataAnalysisHandler : IRequestHandler<RunMetadataAnalysisRequest, ApiResponse<MetadataRunResultDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public RunMetadataAnalysisHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<MetadataRunResultDto>> Handle(RunMetadataAnalysisRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.MetadataAnalysisService
            .RunAsync(_currentUser.OrganizationId, request.WebsiteId, request.AuditId, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<MetadataRunResultDto>.Ok(result);
    }
}
