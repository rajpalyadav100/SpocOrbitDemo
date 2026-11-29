using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.LinksImages;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Commands.UpdateLinksImagesIssueStatus;

public class UpdateLinksImagesIssueStatusHandler : IRequestHandler<UpdateLinksImagesIssueStatusRequest, ApiResponse<LinksImagesStatusUpdateDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public UpdateLinksImagesIssueStatusHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<LinksImagesStatusUpdateDto>> Handle(UpdateLinksImagesIssueStatusRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.LinksImagesService
            .UpdateIssueStatusAsync(_currentUser.OrganizationId, _currentUser.UserId, request.WebsiteId, request.AuditId, request.IssueId, request.Status, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<LinksImagesStatusUpdateDto>.Ok(result);
    }
}
