using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Cms;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Commands.GenerateCmsPreview;

public class GenerateCmsPreviewHandler : IRequestHandler<GenerateCmsPreviewRequest, ApiResponse<CmsPreviewResultDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GenerateCmsPreviewHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<CmsPreviewResultDto>> Handle(GenerateCmsPreviewRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.CmsChangeService.PreviewAsync(_currentUser.OrganizationId, _currentUser.UserId, new CmsPreviewInput(request.WebsiteId, request.ConnectionId, request.Items), cancellationToken).ConfigureAwait(false);
        return ApiResponse<CmsPreviewResultDto>.Ok(result, "Preview generated.");
    }
}
