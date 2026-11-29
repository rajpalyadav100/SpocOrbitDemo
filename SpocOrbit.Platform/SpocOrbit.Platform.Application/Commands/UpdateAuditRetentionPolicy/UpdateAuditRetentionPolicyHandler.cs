using MediatR;
using SpocOrbit.Platform.Application.Models.AuditRetention;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Commands.UpdateAuditRetentionPolicy;

public class UpdateAuditRetentionPolicyHandler : IRequestHandler<UpdateAuditRetentionPolicyRequest, ApiResponse<AuditRetentionPolicyDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public UpdateAuditRetentionPolicyHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<AuditRetentionPolicyDto>> Handle(UpdateAuditRetentionPolicyRequest request, CancellationToken cancellationToken)
    {
        var input = new AuditRetentionInput(request.SnapshotRetentionDays, request.PageDataRetentionDays, request.ComparisonRetentionDays, request.AutoCleanupEnabled);
        var result = await _serviceContainer.AuditRetentionService
            .UpdatePolicyAsync(_currentUser.OrganizationId, _currentUser.UserId, request.WebsiteId, input, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<AuditRetentionPolicyDto>.Ok(result);
    }
}
