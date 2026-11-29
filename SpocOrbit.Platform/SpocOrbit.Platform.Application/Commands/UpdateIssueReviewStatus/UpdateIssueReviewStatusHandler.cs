using MediatR;
using SpocOrbit.Platform.Application.Models.AuditHistory;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Commands.UpdateIssueReviewStatus;

public class UpdateIssueReviewStatusHandler : IRequestHandler<UpdateIssueReviewStatusRequest, ApiResponse<IssueLifecycleItemDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public UpdateIssueReviewStatusHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<IssueLifecycleItemDto>> Handle(UpdateIssueReviewStatusRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.AuditHistoryService
            .UpdateReviewStatusAsync(_currentUser.OrganizationId, _currentUser.UserId, request.WebsiteId, request.FindingId, request.ReviewStatus, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<IssueLifecycleItemDto>.Ok(result);
    }
}
