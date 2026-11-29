using MediatR;
using SpocOrbit.Platform.Application.Models.AuditRetention;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.GetAuditRetentionPolicy;

public class GetAuditRetentionPolicyHandler : IRequestHandler<GetAuditRetentionPolicyRequest, ApiResponse<AuditRetentionPolicyDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GetAuditRetentionPolicyHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<AuditRetentionPolicyDto>> Handle(GetAuditRetentionPolicyRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.AuditRetentionService
            .GetPolicyAsync(_currentUser.OrganizationId, request.WebsiteId, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<AuditRetentionPolicyDto>.Ok(result);
    }
}
