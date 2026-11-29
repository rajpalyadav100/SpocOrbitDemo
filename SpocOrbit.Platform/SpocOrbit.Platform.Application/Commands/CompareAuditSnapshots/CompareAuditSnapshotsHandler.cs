using MediatR;
using SpocOrbit.Platform.Application.Models.AuditHistory;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Commands.CompareAuditSnapshots;

public class CompareAuditSnapshotsHandler : IRequestHandler<CompareAuditSnapshotsRequest, ApiResponse<AuditComparisonDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public CompareAuditSnapshotsHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<AuditComparisonDto>> Handle(CompareAuditSnapshotsRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.AuditHistoryService
            .CompareAsync(_currentUser.OrganizationId, _currentUser.UserId, request.WebsiteId, request.FromSnapshotId, request.ToSnapshotId, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<AuditComparisonDto>.Ok(result);
    }
}
