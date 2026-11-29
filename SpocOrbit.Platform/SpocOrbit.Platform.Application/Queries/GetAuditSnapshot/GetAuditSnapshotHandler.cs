using MediatR;
using SpocOrbit.Platform.Application.Models.AuditHistory;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.GetAuditSnapshot;

public class GetAuditSnapshotHandler : IRequestHandler<GetAuditSnapshotRequest, ApiResponse<AuditSnapshotDetailDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GetAuditSnapshotHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<AuditSnapshotDetailDto>> Handle(GetAuditSnapshotRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.AuditHistoryService
            .GetSnapshotAsync(_currentUser.OrganizationId, request.WebsiteId, request.SnapshotId, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<AuditSnapshotDetailDto>.Ok(result);
    }
}
