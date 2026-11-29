using MediatR;
using SpocOrbit.Platform.Application.Models.AuditHistory;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Commands.UpdateTechnicalFindingStatus;

/// <summary>GAP-24: thin handler; the tenant and actor come from the authenticated user only.</summary>
public class UpdateTechnicalFindingStatusHandler : IRequestHandler<UpdateTechnicalFindingStatusRequest, ApiResponse<OnPageIssueStatusUpdateDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public UpdateTechnicalFindingStatusHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<OnPageIssueStatusUpdateDto>> Handle(UpdateTechnicalFindingStatusRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.TechnicalSeoService
            .UpdateFindingStatusAsync(_currentUser.OrganizationId, _currentUser.UserId, request.WebsiteId, request.CrawlJobId, request.FindingId, request.Status,
                cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<OnPageIssueStatusUpdateDto>.Ok(result);
    }
}
