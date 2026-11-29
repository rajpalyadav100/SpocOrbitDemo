using MediatR;
using SpocOrbit.Platform.Application.Models.AuditHistory;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.GetIssueHistory;

public class GetIssueHistoryHandler : IRequestHandler<GetIssueHistoryRequest, ApiResponse<IReadOnlyList<IssueLifecycleEventDto>>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GetIssueHistoryHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<IReadOnlyList<IssueLifecycleEventDto>>> Handle(GetIssueHistoryRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.AuditHistoryService
            .GetIssueHistoryAsync(_currentUser.OrganizationId, request.WebsiteId, request.FindingId, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<IReadOnlyList<IssueLifecycleEventDto>>.Ok(result);
    }
}
