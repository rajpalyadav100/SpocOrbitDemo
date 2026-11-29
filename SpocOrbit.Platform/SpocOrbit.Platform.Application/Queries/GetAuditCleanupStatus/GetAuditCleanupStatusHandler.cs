using MediatR;
using SpocOrbit.Platform.Application.Models.AuditRetention;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.GetAuditCleanupStatus;

public class GetAuditCleanupStatusHandler : IRequestHandler<GetAuditCleanupStatusRequest, ApiResponse<AuditCleanupStatusDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GetAuditCleanupStatusHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<AuditCleanupStatusDto>> Handle(GetAuditCleanupStatusRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.AuditRetentionService
            .GetCleanupStatusAsync(_currentUser.OrganizationId, request.WebsiteId, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<AuditCleanupStatusDto>.Ok(result);
    }
}
