using MediatR;
using SpocOrbit.Platform.Application.Models.AuditHistory;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Commands.UpdateSitemapIssueStatus;

/// <summary>GAP-24: thin handler; the tenant and actor come from the authenticated user only.</summary>
public class UpdateSitemapIssueStatusHandler : IRequestHandler<UpdateSitemapIssueStatusRequest, ApiResponse<OnPageIssueStatusUpdateDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public UpdateSitemapIssueStatusHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<OnPageIssueStatusUpdateDto>> Handle(UpdateSitemapIssueStatusRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.SitemapAuditService
            .UpdateIssueStatusAsync(_currentUser.OrganizationId, _currentUser.UserId, request.WebsiteId, request.CrawlJobId, request.IssueId, request.Status,
                cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<OnPageIssueStatusUpdateDto>.Ok(result);
    }
}
