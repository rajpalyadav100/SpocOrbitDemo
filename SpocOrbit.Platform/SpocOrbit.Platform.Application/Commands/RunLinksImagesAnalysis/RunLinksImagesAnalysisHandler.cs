using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.LinksImages;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Commands.RunLinksImagesAnalysis;

public class RunLinksImagesAnalysisHandler : IRequestHandler<RunLinksImagesAnalysisRequest, ApiResponse<LinksImagesRunResultDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public RunLinksImagesAnalysisHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<LinksImagesRunResultDto>> Handle(RunLinksImagesAnalysisRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.LinksImagesService
            .RunAsync(_currentUser.OrganizationId, request.WebsiteId, request.AuditId, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<LinksImagesRunResultDto>.Ok(result, result.Message);
    }
}
