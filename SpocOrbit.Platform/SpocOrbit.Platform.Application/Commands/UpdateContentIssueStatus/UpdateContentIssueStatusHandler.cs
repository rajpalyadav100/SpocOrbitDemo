using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Content;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Commands.UpdateContentIssueStatus;

public class UpdateContentIssueStatusHandler : IRequestHandler<UpdateContentIssueStatusRequest, ApiResponse<ContentStatusUpdateDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public UpdateContentIssueStatusHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<ContentStatusUpdateDto>> Handle(UpdateContentIssueStatusRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.ContentAnalysisService
            .UpdateIssueStatusAsync(_currentUser.OrganizationId, _currentUser.UserId, request.WebsiteId, request.AuditId, request.IssueId, request.Status, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<ContentStatusUpdateDto>.Ok(result);
    }
}
